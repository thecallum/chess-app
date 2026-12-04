using ChessApp.Api.Hubs.Responses;
using ChessApp.Api.Models;

namespace ChessApp.Api.Tests.Hubs.Responses;

public class GameStateResponseFactoryTests
{
    [Fact]
    public void Create_MapsGameIdAndStatus()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        var game = new Game(playerId, PieceColour.White) { Status = GameStatus.Completed };

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Equal(game.Id, response.GameId);
        Assert.Equal("completed", response.Status);
    }

    [Fact]
    public void Create_MapsPositionAndClocks()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        var lastMoveAt = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var game = new Game(playerId, PieceColour.White)
        {
            GameState = "position",
            CurrentMove = 3,
            WhiteTimeRemainingMs = 590_000,
            BlackTimeRemainingMs = 580_000,
            LastMoveAt = lastMoveAt,
        };

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Equal("position", response.GameState);
        Assert.Equal(3, response.CurrentMove);
        Assert.Equal(590_000, response.WhiteTimeRemainingMs);
        Assert.Equal(580_000, response.BlackTimeRemainingMs);
        Assert.Equal(lastMoveAt, response.LastMoveAt);
    }

    [Fact]
    public void Create_WhenGameNotEnded_ReturnsNoResultOrWinner()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        var game = new Game(playerId, PieceColour.White) { Status = GameStatus.InProgress };

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Null(response.Result);
        Assert.Null(response.Winner);
    }

    [Theory]
    [InlineData(PieceColour.White, "white")]
    [InlineData(PieceColour.Black, "black")]
    public void Create_WhenGameWon_ReturnsResultAndTheWinnersColour(PieceColour winner, string expected)
    {
        // Arrange
        var white = Guid.NewGuid();
        var black = Guid.NewGuid();
        var game = new Game(white, PieceColour.White)
        {
            BlackClientId = black,
            Status = GameStatus.Completed,
            Result = GameResult.Checkmate,
            WinningPlayerId = winner == PieceColour.White ? white : black,
        };

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Equal("Checkmate", response.Result);
        Assert.Equal(expected, response.Winner);
    }

    [Fact]
    public void Create_WhenGameDrawn_ReturnsResultWithNoWinner()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        var game = new Game(playerId, PieceColour.White)
        {
            BlackClientId = Guid.NewGuid(),
            Status = GameStatus.Completed,
            Result = GameResult.Stalemate,
        };

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Equal("Stalemate", response.Result);
        Assert.Null(response.Winner);
    }

    // A game in progress with white and black joined, and the given latest offer.
    private static Game NewActiveGame(Guid white, Guid black, DrawOffer? offer) =>
        new(white, PieceColour.White)
        {
            BlackClientId = black,
            Status = GameStatus.InProgress,
            LatestDrawOffer = offer,
        };

    [Fact]
    public void Create_WhenGameHasNoDrawOffer_ReturnsNoDrawOffer()
    {
        // Arrange
        var game = NewActiveGame(Guid.NewGuid(), Guid.NewGuid(), offer: null);

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Null(response.DrawOffer);
    }

    [Fact]
    public void Create_WhenGameNotActive_ReturnsNoDrawOffer()
    {
        // Arrange
        var white = Guid.NewGuid();
        var game = NewActiveGame(white, Guid.NewGuid(), new DrawOffer(Guid.NewGuid(), white, DateTime.UtcNow));
        game.Status = GameStatus.Completed;

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Null(response.DrawOffer);
    }

    [Fact]
    public void Create_WhenDrawOfferAccepted_ReturnsNoDrawOffer()
    {
        // Arrange: an accepted offer shows as the game's result, not as an offer.
        var white = Guid.NewGuid();
        var offer = new DrawOffer(Guid.NewGuid(), white, DateTime.UtcNow) { Status = DrawOfferStatus.Accepted };
        var game = NewActiveGame(white, Guid.NewGuid(), offer);

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Null(response.DrawOffer);
    }

    [Theory]
    [InlineData(DrawOfferStatus.Pending, "offered")]
    [InlineData(DrawOfferStatus.Rejected, "rejected")]
    [InlineData(DrawOfferStatus.Withdrawn, "withdrawn")]
    public void Create_WhenGameHasDrawOffer_ReturnsItsStatusText(DrawOfferStatus status, string expected)
    {
        // Arrange
        var white = Guid.NewGuid();
        var offer = new DrawOffer(Guid.NewGuid(), white, DateTime.UtcNow) { Status = status };
        var game = NewActiveGame(white, Guid.NewGuid(), offer);

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Equal(expected, response.DrawOffer?.Status);
    }

    [Theory]
    [InlineData(PieceColour.White, "white")]
    [InlineData(PieceColour.Black, "black")]
    public void Create_WhenGameHasDrawOffer_ReturnsTheColourOfThePlayerWhoOfferedIt(PieceColour offerer, string expected)
    {
        // Arrange
        var white = Guid.NewGuid();
        var black = Guid.NewGuid();
        var offeredById = offerer == PieceColour.White ? white : black;
        var offer = new DrawOffer(Guid.NewGuid(), offeredById, DateTime.UtcNow);
        var game = NewActiveGame(white, black, offer);

        // Act
        var response = GameStateResponseFactory.Create(game);

        // Assert
        Assert.Equal(expected, response.DrawOffer?.OfferedBy);
    }
}
