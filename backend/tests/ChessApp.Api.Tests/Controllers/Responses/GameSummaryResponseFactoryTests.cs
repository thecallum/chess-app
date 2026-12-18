using ChessApp.Api.Controllers.Responses;
using ChessApp.Api.Models;

namespace ChessApp.Api.Tests.Controllers.Responses;

public class GameSummaryResponseFactoryTests
{
    private readonly Guid _whiteId = Guid.NewGuid();
    private readonly Guid _blackId = Guid.NewGuid();

    // A game with both players seated. White starts, so it's white's move.
    private Game NewGame(GameStatus status = GameStatus.InProgress) =>
        new(_whiteId, PieceColour.White, "ABC123") { BlackClientId = _blackId, Status = status };

    [Fact]
    public void Create_MapsGameIdAndTimes()
    {
        // Arrange
        var game = NewGame();

        // Act
        var response = GameSummaryResponseFactory.Create(game, _whiteId);

        // Assert
        Assert.Equal(game.Id, response.GameId);
        Assert.Equal(game.CreatedAt, response.CreatedAt);
        Assert.Null(response.CompletedAt);
    }

    [Theory]
    [InlineData(true, "white")]
    [InlineData(false, "black")]
    public void Create_ReturnsThePlayersOwnColour(bool playerIsWhite, string expected)
    {
        // Arrange
        var game = NewGame();
        var playerId = playerIsWhite ? _whiteId : _blackId;

        // Act
        var response = GameSummaryResponseFactory.Create(game, playerId);

        // Assert
        Assert.Equal(expected, response.Colour);
    }

    [Theory]
    [InlineData(GameStatus.WaitingForOpponent, "waiting")]
    [InlineData(GameStatus.WaitingForFirstMove, "in_progress")]
    [InlineData(GameStatus.InProgress, "in_progress")]
    [InlineData(GameStatus.Completed, "completed")]
    public void Create_MapsTheStatus(GameStatus status, string expected)
    {
        // Arrange
        var game = NewGame(status);

        // Act
        var response = GameSummaryResponseFactory.Create(game, _whiteId);

        // Assert
        Assert.Equal(expected, response.Status);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Create_WhenGameIsActive_IsMyTurnIsTrueOnlyForThePlayerToMove(bool playerIsWhite, bool expected)
    {
        // Arrange: a new game, so it's white's move.
        var game = NewGame();
        var playerId = playerIsWhite ? _whiteId : _blackId;

        // Act
        var response = GameSummaryResponseFactory.Create(game, playerId);

        // Assert
        Assert.Equal(expected, response.IsMyTurn);
    }

    [Fact]
    public void Create_WhenGameIsWaitingForOpponent_IsNotMyTurn()
    {
        // Arrange
        var game = new Game(_whiteId, PieceColour.White, "ABC123");

        // Act
        var response = GameSummaryResponseFactory.Create(game, _whiteId);

        // Assert
        Assert.False(response.IsMyTurn);
    }

    [Fact]
    public void Create_WhenGameIsCompleted_IsNotMyTurn()
    {
        // Arrange
        var game = NewGame();
        game.Resign(PieceColour.Black, DateTime.UtcNow);

        // Act
        var response = GameSummaryResponseFactory.Create(game, _whiteId);

        // Assert
        Assert.False(response.IsMyTurn);
    }

    [Fact]
    public void Create_WhenGameIsUnfinished_HasNoResultOrWinner()
    {
        // Arrange
        var game = NewGame();

        // Act
        var response = GameSummaryResponseFactory.Create(game, _whiteId);

        // Assert
        Assert.Null(response.Result);
        Assert.Null(response.Winner);
    }

    [Fact]
    public void Create_WhenGameWasWon_ReturnsTheResultAndTheWinnersColour()
    {
        // Arrange: black resigns, so white wins.
        var game = NewGame();
        var now = DateTime.UtcNow;
        game.Resign(PieceColour.Black, now);

        // Act
        var response = GameSummaryResponseFactory.Create(game, _blackId);

        // Assert
        Assert.Equal("Resignation", response.Result);
        Assert.Equal("white", response.Winner);
        Assert.Equal(now, response.CompletedAt);
    }

    [Fact]
    public void Create_WhenGameWasDrawn_HasAResultAndNoWinner()
    {
        // Arrange
        var game = NewGame();
        game.DrawByAgreement(DateTime.UtcNow);

        // Act
        var response = GameSummaryResponseFactory.Create(game, _whiteId);

        // Assert
        Assert.Equal("DrawByAgreement", response.Result);
        Assert.Null(response.Winner);
    }
}
