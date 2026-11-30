using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum ConfirmGameEndError { NotFound, AccessDenied }

public sealed record ConfirmGameEndResult(Game? Game, ConfirmGameEndError? Error);

// A client's clock reached zero. The server checks its own clock and ends the game
// on timeout. Otherwise nothing changes.
public sealed class ConfirmGameEndUseCase : IConfirmGameEndUseCase
{
    private readonly IGamesGateway _gamesGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;

    public ConfirmGameEndUseCase(
        IGamesGateway gamesGateway,
        TimeProvider timeProvider,
        IGameNotifier gameNotifier)
    {
        _gamesGateway = gamesGateway;
        _timeProvider = timeProvider;
        _gameNotifier = gameNotifier;
    }

    public async Task<ConfirmGameEndResult> ExecuteAsync(Guid playerId, Guid gameId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return new(null, ConfirmGameEndError.NotFound);

        if (!game.IsParticipant(playerId)) return new(null, ConfirmGameEndError.AccessDenied);

        var colourToMove = game.ColourToMove();
        var hasTimedOut = game.IsGameActive() && game.CalculateTimeRemaining(colourToMove, now) <= 0;

        if (!hasTimedOut) return new(game, null);

        game.CompleteByTimeOut(colourToMove, now);

        // False means a move or the other player's confirm got there first, and that
        // already sent both players the new state.
        if (!await _gamesGateway.SaveAsync(game, game.CurrentMove)) return new(game, null);

        await _gameNotifier.SendGameStateAsync(game);

        return new(game, null);
    }
}
