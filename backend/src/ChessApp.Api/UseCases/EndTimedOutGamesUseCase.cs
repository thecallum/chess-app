using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

// Run by the scheduler, for games where neither client called ConfirmGameEnd.
public sealed class EndTimedOutGamesUseCase : IEndTimedOutGamesUseCase
{
    // Gives the players' clients time to call ConfirmGameEnd themselves first.
    private static readonly TimeSpan Offset = TimeSpan.FromSeconds(10);

    private readonly IGamesGateway _gamesGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;
    private readonly ILogger<EndTimedOutGamesUseCase> _logger;

    public EndTimedOutGamesUseCase(
        IGamesGateway gamesGateway,
        TimeProvider timeProvider,
        IGameNotifier gameNotifier,
        ILogger<EndTimedOutGamesUseCase> logger)
    {
        _gamesGateway = gamesGateway;
        _timeProvider = timeProvider;
        _gameNotifier = gameNotifier;
        _logger = logger;
    }

    public async Task<int> ExecuteAsync()
    {
        var gameIds = await _gamesGateway.GetTimedOutGameIdsAsync(Offset);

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
                _logger.LogError(exception, "Failed to end timed out game {GameId}", gameId);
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
        if (!game.TryCompleteByTimeOut(now)) return false;

        // False means a move or a client's ConfirmGameEnd got there first.
        if (!await _gamesGateway.SaveMoveAsync(game, game.CurrentMove)) return false;

        await _gameNotifier.SendGameStateAsync(game);

        return true;
    }
}
