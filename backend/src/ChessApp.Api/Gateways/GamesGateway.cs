using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ChessApp.Api.Gateways;

public sealed class GamesGateway : IGamesGateway
{
    private readonly ChessDbContext _db;
    private readonly TimeProvider _timeProvider;

    public GamesGateway(ChessDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<bool> CreateGameAsync(Game game)
    {
        _db.Games.Add(game);
        try
        {
            await _db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // The invite code is taken. Stop the context retrying this game on its next save.
            _db.Entry(game).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<Game?> GetGameByIdAsync(Guid id)
    {
        var game = await _db.Games.AsNoTracking().SingleOrDefaultAsync(g => g.Id == id);
        if (game is null) return null;

        game.LatestDrawOffer = await _db.DrawOffers.AsNoTracking()
            .Where(o => o.GameId == id)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();

        return game;
    }

    public Task<List<Game>> GetGamesForPlayerAsync(Guid playerId, int limit)
    {
        return _db.Games.AsNoTracking()
            .Where(g => (g.WhiteClientId == playerId || g.BlackClientId == playerId)
                && g.Status != GameStatus.Completed
                && g.CompletedAt == null)
            .OrderByDescending(g => g.CreatedAt)
            .Take(limit)
            .ToListAsync();
    }

    public Task<List<Guid>> GetTimedOutGameIdsAsync(TimeSpan offset)
    {
        var cutoff = _timeProvider.GetUtcNow().UtcDateTime - offset;

        return _db.Games.AsNoTracking()
            .Where(g => g.Status != GameStatus.WaitingForOpponent
                && g.Status != GameStatus.Completed
                && g.CompletedAt == null
                && g.LastMoveAt != null)
            // The player to move's clock ran out before the cutoff. White plays the odd moves.
            .Where(g => g.LastMoveAt!.Value.AddSeconds(
                (g.CurrentMove % 2 == 1 ? g.WhiteTimeRemainingMs : g.BlackTimeRemainingMs) / 1000.0) < cutoff)
            .Select(g => g.Id)
            .ToListAsync();
    }

    public Task<bool> HasActiveGameAsync(Guid playerId)
    {
        return _db.Games.AsNoTracking()
            .AnyAsync(g => (g.WhiteClientId == playerId || g.BlackClientId == playerId)
                && (g.Status == GameStatus.WaitingForFirstMove || g.Status == GameStatus.InProgress)
                && g.CompletedAt == null);
    }

    public Task<List<Guid>> GetStaleGameIdsAsync(TimeSpan maxAge)
    {
        var cutoff = _timeProvider.GetUtcNow().UtcDateTime - maxAge;

        return _db.Games.AsNoTracking()
            .Where(g => (g.Status == GameStatus.WaitingForOpponent || g.Status == GameStatus.WaitingForFirstMove)
                && g.CompletedAt == null
                && g.CreatedAt < cutoff)
            .Select(g => g.Id)
            .ToListAsync();
    }

    public async Task<JoinGameByCodeResult> JoinGameByCodeAsync(string code, Guid playerId)
    {
        var game = await _db.Games.AsNoTracking().SingleOrDefaultAsync(g => g.GameInviteCode == code);
        if (game is null) return new(null, JoinGameByCodeError.InvalidCode);

        // Already in this game, so entering the code just takes you back to it.
        if (game.WhiteClientId == playerId || game.BlackClientId == playerId) return new(game, null);

        if (game.Status != GameStatus.WaitingForOpponent) return new(null, JoinGameByCodeError.NotJoinable);
        if (game.WhiteClientId is not null && game.BlackClientId is not null) return new(null, JoinGameByCodeError.GameFull);

        // Each seat update only matches while its seat is still empty. If two players join
        // at once, the database lets exactly one of them match, so no transaction is needed.
        var seated = game.WhiteClientId is null
            ? await SeatAsWhiteAsync(game.Id, playerId)
            : await SeatAsBlackAsync(game.Id, playerId);
        // False means the UPDATE matched no rows: another player took the seat, or the game
        // stopped waiting, after the read above. The only way that happens is someone else
        // joining, so it's reported as GameFull. Real database errors aren't caught here.
        // They throw and surface as a 500.
        if (!seated) return new(null, JoinGameByCodeError.GameFull);

        return new(await GetGameByIdAsync(game.Id), null);
    }

    public async Task<bool> SaveMoveAsync(Game game, int expectedMove)
    {
        var rows = await _db.Games
            .Where(g => g.Id == game.Id
                && g.CurrentMove == expectedMove
                && g.Status != GameStatus.Completed)
            .ExecuteUpdateAsync(s => s
                .SetProperty(g => g.GameState, game.GameState)
                .SetProperty(g => g.Moves, game.Moves)
                .SetProperty(g => g.CurrentMove, game.CurrentMove)
                .SetProperty(g => g.WhiteTimeRemainingMs, game.WhiteTimeRemainingMs)
                .SetProperty(g => g.BlackTimeRemainingMs, game.BlackTimeRemainingMs)
                .SetProperty(g => g.LastMoveAt, game.LastMoveAt)
                .SetProperty(g => g.StartedAt, game.StartedAt)
                .SetProperty(g => g.CompletedAt, game.CompletedAt)
                .SetProperty(g => g.Status, game.Status)
                .SetProperty(g => g.Result, game.Result)
                .SetProperty(g => g.WinningPlayerId, game.WinningPlayerId));

        // No row matched: another request changed the game after it was read.
        return rows == 1;
    }

    public async Task<bool> CompleteGameAsync(Game game)
    {
        var rows = await _db.Games
            .Where(g => g.Id == game.Id && g.Status != GameStatus.Completed)
            .ExecuteUpdateAsync(s => s
                .SetProperty(g => g.CompletedAt, game.CompletedAt)
                .SetProperty(g => g.Status, game.Status)
                .SetProperty(g => g.Result, game.Result)
                .SetProperty(g => g.WinningPlayerId, game.WinningPlayerId));

        return rows == 1;
    }

    public async Task<bool> AbandonGameAsync(Game game)
    {
        var rows = await _db.Games
            .Where(g => g.Id == game.Id
                && (g.Status == GameStatus.WaitingForOpponent || g.Status == GameStatus.WaitingForFirstMove))
            .ExecuteUpdateAsync(s => s
                .SetProperty(g => g.CompletedAt, game.CompletedAt)
                .SetProperty(g => g.Status, game.Status)
                .SetProperty(g => g.Result, game.Result)
                .SetProperty(g => g.WinningPlayerId, game.WinningPlayerId));

        return rows == 1;
    }

    private async Task<bool> SeatAsWhiteAsync(Guid gameId, Guid playerId)
    {
        var rows = await _db.Games
            .Where(g => g.Id == gameId && g.Status == GameStatus.WaitingForOpponent && g.WhiteClientId == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(g => g.WhiteClientId, (Guid?)playerId)
                .SetProperty(g => g.Status, GameStatus.WaitingForFirstMove));
        return rows == 1;
    }

    private async Task<bool> SeatAsBlackAsync(Guid gameId, Guid playerId)
    {
        var rows = await _db.Games
            .Where(g => g.Id == gameId && g.Status == GameStatus.WaitingForOpponent && g.BlackClientId == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(g => g.BlackClientId, (Guid?)playerId)
                .SetProperty(g => g.Status, GameStatus.WaitingForFirstMove));
        return rows == 1;
    }
}
