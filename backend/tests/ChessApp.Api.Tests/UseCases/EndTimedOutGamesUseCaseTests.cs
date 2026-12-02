using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Game's TryCompleteByTimeOut is mocked here, and its own logic is tested in GameTests.
public class EndTimedOutGamesUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IGamesGateway> _gateway = new();
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly Mock<IGameNotifier> _gameNotifier = new();

    public EndTimedOutGamesUseCaseTests()
    {
        _timeProvider.Setup(t => t.GetUtcNow()).Returns(Now);
    }

    private EndTimedOutGamesUseCase NewUseCase() =>
        new(_gateway.Object, _timeProvider.Object, _gameNotifier.Object, NullLogger<EndTimedOutGamesUseCase>.Instance);

    // A stored game that the gateway returns, which times out or not, and saves.
    private Mock<Game> NewStoredGame(bool timesOut)
    {
        var game = new Mock<Game>(Guid.NewGuid(), PieceColour.White, null);
        game.Setup(g => g.TryCompleteByTimeOut(Now.UtcDateTime)).Returns(timesOut);
        _gateway.Setup(g => g.GetGameByIdAsync(game.Object.Id)).ReturnsAsync(game.Object);
        _gateway.Setup(g => g.SaveMoveAsync(game.Object, game.Object.CurrentMove)).ReturnsAsync(true);
        return game;
    }

    private void GatewayFindsTimedOut(params Mock<Game>[] games) =>
        _gateway.Setup(g => g.GetTimedOutGameIdsAsync(It.IsAny<TimeSpan>()))
            .ReturnsAsync(games.Select(g => g.Object.Id).ToList());

    [Fact]
    public async Task Execute_WhenGamesHaveTimedOut_EndsAndSendsEachOne()
    {
        // Arrange
        var first = NewStoredGame(timesOut: true);
        var second = NewStoredGame(timesOut: true);
        GatewayFindsTimedOut(first, second);

        // Act
        var endedCount = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(2, endedCount);
        foreach (var game in new[] { first, second })
        {
            _gateway.Verify(g => g.SaveMoveAsync(game.Object, game.Object.CurrentMove), Times.Once);
            _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object), Times.Once);
        }
    }

    [Fact]
    public async Task Execute_WhenGameNoLongerTimedOut_LeavesIt()
    {
        // Arrange: a move landed after the query, so the game no longer times out.
        var game = NewStoredGame(timesOut: false);
        GatewayFindsTimedOut(game);

        // Act
        var endedCount = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(0, endedCount);
        _gateway.Verify(g => g.SaveMoveAsync(It.IsAny<Game>(), It.IsAny<int>()), Times.Never);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenOneGameFails_StillEndsTheRest()
    {
        // Arrange
        var failing = NewStoredGame(timesOut: true);
        _gateway.Setup(g => g.SaveMoveAsync(failing.Object, It.IsAny<int>())).ThrowsAsync(new InvalidOperationException());
        var working = NewStoredGame(timesOut: true);
        GatewayFindsTimedOut(failing, working);

        // Act
        var endedCount = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(1, endedCount);
        _gameNotifier.Verify(n => n.SendGameStateAsync(working.Object), Times.Once);
    }
}
