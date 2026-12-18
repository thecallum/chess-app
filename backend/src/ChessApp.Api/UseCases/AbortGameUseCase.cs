using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum AbortGameError { NotFound, AccessDenied, GameNotWaiting }

public sealed record AbortGameResult(Game? Game, AbortGameError? Error);

// The host ends a game before an opponent joins. Once someone has joined, they resign instead.
public sealed class AbortGameUseCase : IAbortGameUseCase
{
    private readonly IGamesGateway _gamesGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;

    public AbortGameUseCase(IGamesGateway gamesGateway, TimeProvider timeProvider, IGameNotifier gameNotifier)
    {
        _gamesGateway = gamesGateway;
        _timeProvider = timeProvider;
        _gameNotifier = gameNotifier;
    }

    public async Task<AbortGameResult> ExecuteAsync(Guid playerId, Guid gameId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return new(null, AbortGameError.NotFound);

        // Only the host is seated while the game waits for an opponent.
        if (!game.IsParticipant(playerId)) return new(null, AbortGameError.AccessDenied);

        // An opponent has joined, or the game is over: send the caller the current state.
        if (game.Status != GameStatus.WaitingForOpponent)
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, AbortGameError.GameNotWaiting);
        }

        game.Abandon(now);

        // False means an opponent joined since the game was read.
        if (!await _gamesGateway.AbandonGameAsync(game))
        {
            await _gameNotifier.SendGameStateAsync((await _gamesGateway.GetGameByIdAsync(gameId))!, playerId);
            return new(null, AbortGameError.GameNotWaiting);
        }

        await _gameNotifier.SendGameStateAsync(game);

        return new(game, null);
    }
}
