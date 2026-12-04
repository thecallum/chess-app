using ChessApp.Api.Models;

namespace ChessApp.Api.Gateways.Interfaces;

// Where draw offers are stored. Postgres in production.
public interface IDrawOffersGateway
{
    /// <summary>Saves the offer. Returns false if the game already has a pending offer.</summary>
    Task<bool> CreateAsync(DrawOffer offer);

    Task<DrawOffer?> GetLatestAsync(Guid gameId);

    /// <summary>
    /// Closes the offer as rejected or withdrawn. Returns false if it was no longer pending,
    /// and nothing is saved.
    /// </summary>
    Task<bool> ResolveAsync(Guid offerId, DrawOfferStatus status, DateTime now);

    /// <summary>
    /// Marks the offer accepted and saves how the game ended (status, result, winner and completion
    /// time), together or not at all. Returns false if the offer was no longer pending or the game
    /// was already completed, and nothing is saved.
    /// </summary>
    Task<bool> AcceptAsync(DrawOffer offer, Game game, DateTime now);
}
