using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

// Used when a player leaves, and when their connection to the queue hub closes.
public sealed class LeaveQueueUseCase : ILeaveQueueUseCase
{
    private readonly IQueueGateway _queue;
    private readonly IQueueNotifier _queueNotifier;
    private readonly IQueuePresence _queuePresence;

    public LeaveQueueUseCase(IQueueGateway queue, IQueueNotifier queueNotifier, IQueuePresence queuePresence)
    {
        _queue = queue;
        _queueNotifier = queueNotifier;
        _queuePresence = queuePresence;
    }

    public async Task<bool> ExecuteAsync(Guid playerId)
    {
        _queuePresence.Remove(playerId);

        if (!await _queue.RemoveAsync(playerId)) return false;

        await _queueNotifier.SendQueueUpdatedAsync(await _queue.CountAsync());

        return true;
    }
}
