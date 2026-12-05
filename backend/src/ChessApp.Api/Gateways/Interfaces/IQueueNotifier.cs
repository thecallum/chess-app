namespace ChessApp.Api.Gateways.Interfaces;

// Pushes queue events to players' open pages, for code that doesn't run in the hub.
public interface IQueueNotifier
{
    /// <summary>Tells the player they have been matched, and which game to go to.</summary>
    Task SendMatchFoundAsync(Guid playerId, Guid gameId);

    /// <summary>Tells everyone connected to the queue how many players are waiting.</summary>
    Task SendQueueUpdatedAsync(int playersWaiting);
}
