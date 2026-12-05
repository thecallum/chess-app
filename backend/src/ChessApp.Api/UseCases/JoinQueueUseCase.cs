using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum JoinQueueError { AlreadyInQueue }

public sealed class JoinQueueUseCase : IJoinQueueUseCase
{
    private readonly IQueueGateway _queue;
    private readonly IQueueNotifier _queueNotifier;

    public JoinQueueUseCase(IQueueGateway queue, IQueueNotifier queueNotifier)
    {
        _queue = queue;
        _queueNotifier = queueNotifier;
    }

    // Returns null when the player joined.
    public async Task<JoinQueueError?> ExecuteAsync(Guid playerId)
    {
        if (!await _queue.AddAsync(playerId)) return JoinQueueError.AlreadyInQueue;

        await _queueNotifier.SendQueueUpdatedAsync(await _queue.CountAsync());

        return null;
    }
}
