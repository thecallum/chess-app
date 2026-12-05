using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace ChessApp.Api.Gateways;

// Sends through the queue hub's connections from outside the hub.
public sealed class QueueNotifier : IQueueNotifier
{
    private readonly IHubContext<QueueHub> _hub;

    public QueueNotifier(IHubContext<QueueHub> hub)
    {
        _hub = hub;
    }

    // Clients.User finds a player's connections by the NameIdentifier claim, which is their guest id.
    public Task SendMatchFoundAsync(Guid playerId, Guid gameId) =>
        _hub.Clients.User(playerId.ToString()).SendAsync("MatchFound", new { gameId });

    public Task SendQueueUpdatedAsync(int playersWaiting) =>
        _hub.Clients.All.SendAsync("QueueUpdated", new { playersWaiting });
}
