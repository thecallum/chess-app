using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum ResignError { NotFound, AccessDenied, GameNotActive }

public sealed record ResignResult(Game? Game, ResignError? Error);

public sealed class ResignUseCase : IResignUseCase
{
    private readonly IGamesGateway _gamesGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;

    public ResignUseCase(IGamesGateway gamesGateway, TimeProvider timeProvider, IGameNotifier gameNotifier)
    {
        _gamesGateway = gamesGateway;
        _timeProvider = timeProvider;
        _gameNotifier = gameNotifier;
    }

    public async Task<ResignResult> ExecuteAsync(Guid playerId, Guid gameId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return new(null, ResignError.NotFound);
        if (!game.IsParticipant(playerId)) return new(null, ResignError.AccessDenied);

        // Already over, or not started: send the caller the current state so they catch up.
        if (!game.IsGameActive())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, ResignError.GameNotActive);
        }

        var playerColour = game.WhiteClientId == playerId ? PieceColour.White : PieceColour.Black;
        game.Resign(playerColour, now);

        // Resigning doesn't depend on whose turn it is or the move number, so it only writes
        // how the game ended. False means the game finished first (a checkmate or timeout).
        if (!await _gamesGateway.CompleteGameAsync(game))
        {
            await _gameNotifier.SendGameStateAsync((await _gamesGateway.GetGameByIdAsync(gameId))!, playerId);
            return new(null, ResignError.GameNotActive);
        }

        // The opponent may have moved since the read above, so send the stored position.
        game = (await _gamesGateway.GetGameByIdAsync(gameId))!;
        await _gameNotifier.SendGameStateAsync(game);

        return new(game, null);
    }
}
