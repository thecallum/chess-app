using ChessApp.Api.Models;

namespace ChessApp.Api.Controllers.Responses;

public static class GameSummaryResponseFactory
{
    public static GameSummaryResponse Create(Game game, Guid playerId)
    {
        var colour = game.WhiteClientId == playerId ? PieceColour.White : PieceColour.Black;

        // The winner's colour. Null for a draw or an unfinished game.
        string? winner = null;
        if (game.WinningPlayerId is { } winnerId)
        {
            winner = winnerId == game.WhiteClientId ? "white" : "black";
        }

        var isMyTurn = game.IsGameActive() && game.ColourToMove() == colour;

        return new GameSummaryResponse(
            game.Id,
            colour.ToString().ToLowerInvariant(),
            GameResponseFactory.StatusText(game.Status),
            game.Result?.ToString(),
            winner,
            isMyTurn,
            game.CreatedAt,
            game.CompletedAt);
    }
}
