using ChessApp.Api.Hubs.Responses;

namespace ChessApp.Api.Controllers.Responses;

// A game as seen by one of its players, for creating, joining and loading it.
// State is the same live state the game hub sends, so the board can show
// before the hub connects.
public sealed record GameResponse(
    Guid GameId,
    string Code,
    string Colour,
    string Status,
    GameStateResponse State);
