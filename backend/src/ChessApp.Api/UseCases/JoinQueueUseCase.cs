using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum JoinQueueError { AlreadyInQueue, AlreadyInGame }

public sealed class JoinQueueUseCase : IJoinQueueUseCase
{
    private readonly IQueueGateway _queue;
    private readonly IGamesGateway _games;
    private readonly IQueueNotifier _queueNotifier;
    private readonly IQueuePresence _queuePresence;

    public JoinQueueUseCase(IQueueGateway queue, IGamesGateway games, IQueueNotifier queueNotifier, IQueuePresence queuePresence)
    {
        _queue = queue;
        _games = games;
        _queueNotifier = queueNotifier;
        _queuePresence = queuePresence;
    }

    // Returns null when the player joined.
    public async Task<JoinQueueError?> ExecuteAsync(Guid playerId)
    {
        if (await _games.HasActiveGameAsync(playerId)) return JoinQueueError.AlreadyInGame;

        // Added first, so a failed write leaves one harmless extra job run, not a player who is never matched.
        _queuePresence.Add(playerId);

        if (!await _queue.AddAsync(playerId)) return JoinQueueError.AlreadyInQueue;

        await _queueNotifier.SendQueueUpdatedAsync(await _queue.CountAsync());

        return null;
    }
}
