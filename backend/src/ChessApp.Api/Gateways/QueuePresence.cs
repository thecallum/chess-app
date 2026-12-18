using ChessApp.Api.Gateways.Interfaces;

namespace ChessApp.Api.Gateways;

// In-memory record of who is waiting, so the match job can skip its run without querying the
// database when fewer than two players are waiting. Assumes one API instance.
public sealed class QueuePresence : IQueuePresence
{
    private readonly HashSet<Guid> _playerIds = new();
    private readonly object _lock = new();

    public bool CanMatch
    {
        get
        {
            lock (_lock) return _playerIds.Count >= 2;
        }
    }

    public void Add(Guid playerId)
    {
        lock (_lock) _playerIds.Add(playerId);
    }

    public void Remove(Guid playerId)
    {
        lock (_lock) _playerIds.Remove(playerId);
    }
}
