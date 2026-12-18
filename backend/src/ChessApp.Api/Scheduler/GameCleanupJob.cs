using ChessApp.Api.UseCases.Interfaces;
using Coravel.Invocable;

namespace ChessApp.Api.Scheduler;

// Runs daily on the scheduler. Ends in-progress games whose player to move has run out
// of time, for when neither client is around to call ConfirmGameEnd, and ends games that
// never started.
public sealed class GameCleanupJob : IInvocable
{
    private readonly ILogger<GameCleanupJob> _logger;
    private readonly IEndTimedOutGamesUseCase _endTimedOutGamesUseCase;
    private readonly IEndStaleGamesUseCase _endStaleGamesUseCase;

    public GameCleanupJob(
        ILogger<GameCleanupJob> logger,
        IEndTimedOutGamesUseCase endTimedOutGamesUseCase,
        IEndStaleGamesUseCase endStaleGamesUseCase)
    {
        _logger = logger;
        _endTimedOutGamesUseCase = endTimedOutGamesUseCase;
        _endStaleGamesUseCase = endStaleGamesUseCase;
    }

    public async Task Invoke()
    {
        // Each step is separate, so one failing doesn't stop the other.
        try
        {
            var timedOutCount = await _endTimedOutGamesUseCase.ExecuteAsync();
            _logger.LogInformation("Ended {Count} timed out games", timedOutCount);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to end timed out games");
        }

        try
        {
            var staleCount = await _endStaleGamesUseCase.ExecuteAsync();
            _logger.LogInformation("Ended {Count} stale games", staleCount);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to end stale games");
        }
    }
}
