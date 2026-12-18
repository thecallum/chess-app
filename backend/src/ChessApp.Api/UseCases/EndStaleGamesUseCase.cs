using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

// Run by the scheduler to end games nobody joined, or where nobody made a move.
public sealed class EndStaleGamesUseCase : IEndStaleGamesUseCase
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    private readonly IGamesGateway _gamesGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;
    private readonly ILogger<EndStaleGamesUseCase> _logger;

    public EndStaleGamesUseCase(
        IGamesGateway gamesGateway,
        TimeProvider timeProvider,
        IGameNotifier gameNotifier,
        ILogger<EndStaleGamesUseCase> logger)
    {
        _gamesGateway = gamesGateway;
        _timeProvider = timeProvider;
        _gameNotifier = gameNotifier;
        _logger = logger;
    }

    public async Task<int> ExecuteAsync()
    {
        var gameIds = await _gamesGateway.GetStaleGameIdsAsync(MaxAge);

        var endedCount = 0;
        foreach (var gameId in gameIds)
        {
            // One game failing shouldn't stop the rest from ending.
            try
            {
                if (await EndGameAsync(gameId)) endedCount++;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to end stale game {GameId}", gameId);
            }
        }

        return endedCount;
    }

    private async Task<bool> EndGameAsync(Guid gameId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return false;

        // Checked again, as a move may have landed since the query.
        if (!game.IsWaitingToStart()) return false;

        game.Abandon(now);

        // False means a player joined or moved since the game was read.
        if (!await _gamesGateway.AbandonGameAsync(game)) return false;

        await _gameNotifier.SendGameStateAsync(game);

        return true;
    }
}
