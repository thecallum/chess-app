namespace ChessApp.Api.Gateways.Interfaces;

public interface IQueuePresence
{
    bool CanMatch { get; }
    void Add(Guid playerId);
    void Remove(Guid playerId);
}
