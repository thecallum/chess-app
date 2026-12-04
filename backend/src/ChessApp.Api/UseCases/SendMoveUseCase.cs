using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum SendMoveError { NotFound, AccessDenied, GameNotActive, RepeatedMove, StaleMove, NotYourTurn, OutOfTime, IllegalMove }

public sealed record SendMoveResult(Game? Game, SendMoveError? Error);

public sealed class SendMoveUseCase : ISendMoveUseCase
{
    private readonly IGamesGateway _gamesGateway;
    private readonly IDrawOffersGateway _drawOffersGateway;
    private readonly IChessEngine _chessEngine;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;

    public SendMoveUseCase(
        IGamesGateway games,
        IDrawOffersGateway drawOffersGateway,
        IChessEngine chessEngine,
        TimeProvider timeProvider,
        IGameNotifier gameNotifier)
    {
        _gamesGateway = games;
        _drawOffersGateway = drawOffersGateway;
        _chessEngine = chessEngine;
        _timeProvider = timeProvider;
        _gameNotifier = gameNotifier;
    }

    public async Task<SendMoveResult> ExecuteAsync(Guid playerId, Guid gameId, int moveId, string move)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return new(null, SendMoveError.NotFound);

        var playerColour = game.WhiteClientId == playerId ? PieceColour.White : PieceColour.Black;

        var gameStateError = ValidateGameState(game, playerId, playerColour, moveId, move);

        // A resend of a move that already went through: send the current state again,
        // which re-syncs the client. The hub treats it as a success.
        if (gameStateError == SendMoveError.RepeatedMove) await _gameNotifier.SendGameStateAsync(game);

        // The client is behind: send them the current state so they catch up.
        if (gameStateError is SendMoveError.GameNotActive or SendMoveError.StaleMove or SendMoveError.NotYourTurn)
            await _gameNotifier.SendGameStateAsync(game, playerId);
        if (gameStateError is not null) return new(null, gameStateError);

        var timeRemaining = game.CalculateTimeRemaining(playerColour, now);

        // Out of time: the move isn't played, and the opponent wins.
        if (timeRemaining < 0)
        {
            game.CompleteByTimeOut(playerColour, now);
            if (!await _gamesGateway.SaveMoveAsync(game, moveId)) return new(null, SendMoveError.StaleMove);

            await _gameNotifier.SendGameStateAsync(game);
            return new(game, SendMoveError.OutOfTime);
        }

        var result = _chessEngine.MakeMove(game.GameState, move);
        if (!result.IsLegal) return new(null, SendMoveError.IllegalMove);

        if (game.CurrentMove == 1) game.Start(now);

        game.RecordMove(move, result.Fen!, playerColour, timeRemaining, now);

        if (result.End is not null) game.Complete(result.End.Value, result.Winner, now);

        // Everything above only changed the game in memory. This is the one write, and it
        // only goes through if nobody else changed the game since it was read.
        if (!await _gamesGateway.SaveMoveAsync(game, moveId)) return new(null, SendMoveError.StaleMove);

        await CloseDrawOfferAsync(game, playerId, now);

        // Both players get the new state: position, clocks, and the result if it ended.
        await _gameNotifier.SendGameStateAsync(game);

        return new(game, null);
    }

    // A move closes a pending draw offer: rejected if the opponent moved, withdrawn if the offerer did.
    private async Task CloseDrawOfferAsync(Game game, Guid playerId, DateTime now)
    {
        if (game.LatestDrawOffer is not { } offer || !offer.IsPending()) return;

        var status = offer.OfferedById == playerId ? DrawOfferStatus.Withdrawn : DrawOfferStatus.Rejected;

        if (await _drawOffersGateway.ResolveAsync(offer.Id, status, now))
        {
            offer.Status = status;
            offer.ResolvedAt = now;
            return;
        }

        // Closed by someone else since the game was read, so show its stored state.
        game.LatestDrawOffer = await _drawOffersGateway.GetLatestAsync(game.Id);
    }

    // Null when the player is in the game, the game is active, the client is on the
    // current move and it's their turn.
    private static SendMoveError? ValidateGameState(Game game, Guid playerId, PieceColour playerColour, int moveId, string move)
    {
        if (!game.IsParticipant(playerId)) return SendMoveError.AccessDenied;

        // A resend of a move that already went through. Checked before IsGameActive so
        // a resent game-ending move is still recognised.
        if (game.IsRepeatOfLastMove(moveId, playerColour, move)) return SendMoveError.RepeatedMove;

        if (!game.IsGameActive()) return SendMoveError.GameNotActive;

        // The client acted on an older position than the stored one.
        if (moveId != game.CurrentMove) return SendMoveError.StaleMove;

        if (!game.IsPlayersTurn(playerColour)) return SendMoveError.NotYourTurn;

        return null;
    }
}
