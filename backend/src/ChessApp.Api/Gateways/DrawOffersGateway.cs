using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ChessApp.Api.Gateways;

public sealed class DrawOffersGateway : IDrawOffersGateway
{
    private readonly ChessDbContext _db;

    public DrawOffersGateway(ChessDbContext db)
    {
        _db = db;
    }

    public async Task<bool> CreateAsync(DrawOffer offer)
    {
        _db.DrawOffers.Add(offer);
        try
        {
            await _db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // The game already has a pending offer. Stop the context retrying this one on its next save.
            _db.Entry(offer).State = EntityState.Detached;
            return false;
        }
    }

    public Task<DrawOffer?> GetLatestAsync(Guid gameId) =>
        _db.DrawOffers.AsNoTracking()
            .Where(o => o.GameId == gameId)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();

    public async Task<bool> ResolveAsync(Guid offerId, DrawOfferStatus status, DateTime now)
    {
        var rows = await _db.DrawOffers
            .Where(o => o.Id == offerId && o.Status == DrawOfferStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, status)
                .SetProperty(o => o.ResolvedAt, (DateTime?)now));

        return rows == 1;
    }

    public async Task<bool> AcceptAsync(DrawOffer offer, Game game, DateTime now)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();

        var offerRows = await _db.DrawOffers
            .Where(o => o.Id == offer.Id && o.Status == DrawOfferStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, DrawOfferStatus.Accepted)
                .SetProperty(o => o.ResolvedAt, (DateTime?)now));
        if (offerRows != 1) return false;

        var gameRows = await _db.Games
            .Where(g => g.Id == game.Id && g.Status != GameStatus.Completed)
            .ExecuteUpdateAsync(s => s
                .SetProperty(g => g.CompletedAt, game.CompletedAt)
                .SetProperty(g => g.Status, game.Status)
                .SetProperty(g => g.Result, game.Result)
                .SetProperty(g => g.WinningPlayerId, game.WinningPlayerId));
        if (gameRows != 1) return false;

        await transaction.CommitAsync();
        return true;
    }
}
