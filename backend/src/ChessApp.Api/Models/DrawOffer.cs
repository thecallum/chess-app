namespace ChessApp.Api.Models;

public enum DrawOfferStatus { Pending, Accepted, Rejected, Withdrawn }

public sealed class DrawOffer
{
    // For EF Core to load a stored offer.
    private DrawOffer()
    {
    }

    public DrawOffer(Guid gameId, Guid offeredById, DateTime now)
    {
        GameId = gameId;
        OfferedById = offeredById;
        CreatedAt = now;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid GameId { get; private set; }
    public Guid OfferedById { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ResolvedAt { get; set; }
    public DrawOfferStatus Status { get; set; } = DrawOfferStatus.Pending;

    public bool IsPending() => Status == DrawOfferStatus.Pending;
}
