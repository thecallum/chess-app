namespace ChessApp.Api.Controllers.Responses;

// A game as one line in the player's list of games. No board state.
public sealed record GameSummaryResponse(
    Guid GameId,
    string Colour,
    string Status,
    string? Result,
    string? Winner,
    bool IsMyTurn,
    DateTime CreatedAt,
    DateTime? CompletedAt);
