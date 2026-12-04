namespace ChessApp.Api.Hubs.Responses;

// The latest draw offer in a game. OfferedBy is "white" or "black", and Status is
// "offered", "rejected" or "withdrawn".
public sealed record DrawOfferResponse(string OfferedBy, string Status);
