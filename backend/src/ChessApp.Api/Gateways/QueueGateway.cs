using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ChessApp.Api.Gateways;

public sealed class QueueGateway : IQueueGateway
{
    private readonly ChessDbContext _db;

    public QueueGateway(ChessDbContext db)
    {
        _db = db;
    }

    public async Task<bool> AddAsync(Guid playerId)
    {
        var entry = new QueueEntry { PlayerId = playerId };
        _db.QueueEntries.Add(entry);
        try
        {
            await _db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // The player is already queued. Stop the context retrying this entry on its next save.
            _db.Entry(entry).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<bool> RemoveAsync(Guid playerId)
    {
        var rows = await _db.QueueEntries.Where(e => e.PlayerId == playerId).ExecuteDeleteAsync();
        return rows == 1;
    }

    public Task<List<Guid>> GetWaitingPlayerIdsAsync() =>
        _db.QueueEntries.AsNoTracking()
            .OrderBy(e => e.Id)
            .Select(e => e.PlayerId)
            .ToListAsync();

    public Task<int> CountAsync() => _db.QueueEntries.CountAsync();

    public Task ClearAsync() => _db.QueueEntries.ExecuteDeleteAsync();

    public async Task<bool> CreateMatchAsync(Game game)
    {
        var whiteId = game.WhiteClientId!.Value;
        var blackId = game.BlackClientId!.Value;

        await using var transaction = await _db.Database.BeginTransactionAsync();

        // If a player left after the queue was read, their row is gone and fewer than two match.
        var removed = await _db.QueueEntries
            .Where(e => e.PlayerId == whiteId || e.PlayerId == blackId)
            .ExecuteDeleteAsync();
        if (removed != 2) return false;

        _db.Games.Add(game);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch
        {
            // Stop the context retrying this game on its next save.
            _db.Entry(game).State = EntityState.Detached;
            throw;
        }

        await transaction.CommitAsync();
        return true;
    }
}
