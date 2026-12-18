using ChessApp.Api.Models;

namespace ChessApp.Api.Gateways.Interfaces;

public enum JoinGameByCodeError { InvalidCode, NotJoinable, GameFull }

public sealed record JoinGameByCodeResult(Game? Game, JoinGameByCodeError? Error);

// Where games are stored. Postgres in production.
public interface IGamesGateway
{
    /// <summary>Saves the game. Returns false if the invite code is already taken.</summary>
    Task<bool> CreateGameAsync(Game game);

    Task<Game?> GetGameByIdAsync(Guid id);

    /// <summary>
    /// True if the player is seated in a game that has both players and isn't completed, so one
    /// waiting for a first move or in progress. A game still waiting for an opponent doesn't count.
    /// </summary>
    Task<bool> HasActiveGameAsync(Guid playerId);

    /// <summary>
    /// Up to <paramref name="limit"/> games the player is seated in that aren't completed, newest
    /// first. That includes games still waiting for an opponent.
    /// </summary>
    Task<List<Game>> GetGamesForPlayerAsync(Guid playerId, int limit);

    /// <summary>
    /// Ids of active games where the player to move ran out of time more than
    /// <paramref name="offset"/> ago.
    /// </summary>
    Task<List<Guid>> GetTimedOutGameIdsAsync(TimeSpan offset);

    /// <summary>
    /// Ids of games still waiting for an opponent or a first move that were created more than
    /// <paramref name="maxAge"/> ago.
    /// </summary>
    Task<List<Guid>> GetStaleGameIdsAsync(TimeSpan maxAge);

    /// <summary>Seats the player in the empty colour. Safe if two players join at once.</summary>
    Task<JoinGameByCodeResult> JoinGameByCodeAsync(string code, Guid playerId);

    /// <summary>
    /// Saves everything playing the game can change, in one update: position, moves, move number,
    /// clocks, timings, status and result. Seats and invite code are left alone.
    /// Optimistic locking: only saves if the stored game is still on <paramref name="expectedMove"/>
    /// and not completed. Returns false if it changed since it was read, and nothing is saved.
    /// To end a game without a move, use <see cref="CompleteGameAsync"/>.
    /// </summary>
    Task<bool> SaveMoveAsync(Game game, int expectedMove);

    /// <summary>
    /// Saves only how the game ended: status, result, winner and completion time. The position, moves
    /// and clocks are left alone, so it's safe against a move made since the game was read.
    /// Returns false if the game was already completed, and nothing is saved.
    /// </summary>
    Task<bool> CompleteGameAsync(Game game);

    /// <summary>
    /// Saves how the game ended, like <see cref="CompleteGameAsync"/>, but only if it is still waiting
    /// for an opponent or a first move. Returns false if a player joined or moved since it was read,
    /// and nothing is saved.
    /// </summary>
    Task<bool> AbandonGameAsync(Game game);
}
