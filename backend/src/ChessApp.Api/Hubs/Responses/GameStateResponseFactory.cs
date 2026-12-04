using ChessApp.Api.Controllers.Responses;
using ChessApp.Api.Models;

namespace ChessApp.Api.Hubs.Responses;

public static class GameStateResponseFactory
{
    public static GameStateResponse Create(Game game)
    {
        // The winner's colour, from the stored player id. Null for a draw or an unfinished game.
        string? winner = null;
        if (game.WinningPlayerId is { } winnerId)
        {
            winner = winnerId == game.WhiteClientId ? "white" : "black";
        }

        return new GameStateResponse(
            game.Id,
            GameResponseFactory.StatusText(game.Status),
            game.GameState,
            game.CurrentMove,
            game.WhiteTimeRemainingMs,
            game.BlackTimeRemainingMs,
            game.LastMoveAt,
            game.Result?.ToString(),
            winner,
            CreateDrawOffer(game));
    }

    // Null when there's no offer, or the game is over (an accepted offer shows as the game's result).
    private static DrawOfferResponse? CreateDrawOffer(Game game)
    {
        var offer = game.LatestDrawOffer;
        if (offer is null || !game.IsGameActive()) return null;

        var status = offer.Status switch
        {
            DrawOfferStatus.Pending => "offered",
            DrawOfferStatus.Rejected => "rejected",
            DrawOfferStatus.Withdrawn => "withdrawn",
            _ => null,
        };
        if (status is null) return null;

        var offeredBy = offer.OfferedById == game.WhiteClientId ? "white" : "black";

        return new DrawOfferResponse(offeredBy, status);
    }
}
