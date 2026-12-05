using ChessApp.Api.Models;

namespace ChessApp.Api.Gateways.Interfaces;

// Where the matchmaking queue is stored. Postgres in production.
public interface IQueueGateway
{
    /// <summary>Adds the player to the queue. Returns false if they are already in it.</summary>
    Task<bool> AddAsync(Guid playerId);

    /// <summary>Removes the player from the queue. Returns false if they weren't in it.</summary>
    Task<bool> RemoveAsync(Guid playerId);

    /// <summary>The waiting players, oldest first.</summary>
    Task<List<Guid>> GetWaitingPlayerIdsAsync();

    Task<int> CountAsync();

    /// <summary>Removes everyone from the queue.</summary>
    Task ClearAsync();

    /// <summary>
    /// In one transaction, removes both of the game's players from the queue and saves the game.
    /// Returns false, and saves nothing, unless both players were still in the queue.
    /// </summary>
    Task<bool> CreateMatchAsync(Game game);
}
