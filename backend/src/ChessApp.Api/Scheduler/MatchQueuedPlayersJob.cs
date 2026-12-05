using ChessApp.Api.UseCases.Interfaces;
using Coravel.Invocable;

namespace ChessApp.Api.Scheduler;

// Runs on the scheduler to pair the players waiting in the queue.
public sealed class MatchQueuedPlayersJob : IInvocable
{
    private readonly ILogger<MatchQueuedPlayersJob> _logger;
    private readonly IMatchQueuedPlayersUseCase _matchQueuedPlayersUseCase;

    public MatchQueuedPlayersJob(ILogger<MatchQueuedPlayersJob> logger, IMatchQueuedPlayersUseCase matchQueuedPlayersUseCase)
    {
        _logger = logger;
        _matchQueuedPlayersUseCase = matchQueuedPlayersUseCase;
    }

    public async Task Invoke()
    {
        var matchedCount = await _matchQueuedPlayersUseCase.ExecuteAsync();

        if (matchedCount > 0) _logger.LogInformation("Matched {Count} games from the queue", matchedCount);
    }
}
