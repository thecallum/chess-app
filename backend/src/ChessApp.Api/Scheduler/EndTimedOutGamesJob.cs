using ChessApp.Api.UseCases.Interfaces;
using Coravel.Invocable;

namespace ChessApp.Api.Scheduler;

// Runs on the scheduler to end in-progress games whose player to move has run out
// of time, for when neither client is around to call ConfirmGameEnd.
public sealed class EndTimedOutGamesJob : IInvocable
{
    private readonly ILogger<EndTimedOutGamesJob> _logger;
    private readonly IEndTimedOutGamesUseCase _endTimedOutGamesUseCase;

    public EndTimedOutGamesJob(ILogger<EndTimedOutGamesJob> logger, IEndTimedOutGamesUseCase endTimedOutGamesUseCase)
    {
        _logger = logger;
        _endTimedOutGamesUseCase = endTimedOutGamesUseCase;
    }

    public async Task Invoke()
    {
        var endedCount = await _endTimedOutGamesUseCase.ExecuteAsync();

        _logger.LogInformation("Ended {Count} timed out games", endedCount);
    }
}
