using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Game's Abandon and IsWaitingToStart are mocked here, and their own logic is tested in GameTests.
public class EndStaleGamesUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IGamesGateway> _gateway = new();
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly Mock<IGameNotifier> _gameNotifier = new();

    public EndStaleGamesUseCaseTests()
    {
        _timeProvider.Setup(t => t.GetUtcNow()).Returns(Now);
    }

    private EndStaleGamesUseCase NewUseCase() =>
        new(_gateway.Object, _timeProvider.Object, _gameNotifier.Object, NullLogger<EndStaleGamesUseCase>.Instance);

    // A stored game that the gateway returns, which is still waiting to start or not, and saves.
    private Mock<Game> NewStoredGame(bool stillWaiting, bool saves = true)
    {
        var game = new Mock<Game>(Guid.NewGuid(), PieceColour.White, null);
        game.Setup(g => g.IsWaitingToStart()).Returns(stillWaiting);
        _gateway.Setup(g => g.GetGameByIdAsync(game.Object.Id)).ReturnsAsync(game.Object);
        _gateway.Setup(g => g.AbandonGameAsync(game.Object)).ReturnsAsync(saves);
        return game;
    }

    private void GatewayFindsStale(params Mock<Game>[] games) =>
        _gateway.Setup(g => g.GetStaleGameIdsAsync(It.IsAny<TimeSpan>()))
            .ReturnsAsync(games.Select(g => g.Object.Id).ToList());

    [Fact]
    public async Task Execute_WhenGamesAreStale_AbandonsAndSendsEachOne()
    {
        // Arrange
        var first = NewStoredGame(stillWaiting: true);
        var second = NewStoredGame(stillWaiting: true);
        GatewayFindsStale(first, second);

        // Act
        var endedCount = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(2, endedCount);
        foreach (var game in new[] { first, second })
        {
            game.Verify(g => g.Abandon(Now.UtcDateTime), Times.Once);
            _gateway.Verify(g => g.AbandonGameAsync(game.Object), Times.Once);
            _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object), Times.Once);
        }
    }

    [Fact]
    public async Task Execute_AsksForGamesOlderThanADay()
    {
        // Arrange
        GatewayFindsStale();

        // Act
        await NewUseCase().ExecuteAsync();

        // Assert
        _gateway.Verify(g => g.GetStaleGameIdsAsync(TimeSpan.FromHours(24)), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenGameHasStartedSinceTheQuery_LeavesIt()
    {
        // Arrange: a move landed after the query, so the game is no longer waiting.
        var game = NewStoredGame(stillWaiting: false);
        GatewayFindsStale(game);

        // Act
        var endedCount = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(0, endedCount);
        game.Verify(g => g.Abandon(It.IsAny<DateTime>()), Times.Never);
        _gateway.Verify(g => g.AbandonGameAsync(It.IsAny<Game>()), Times.Never);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenPlayerJoinedBeforeTheSave_DoesNotSend()
    {
        // Arrange: the gateway finds the game no longer waiting, so nothing is saved.
        var game = NewStoredGame(stillWaiting: true, saves: false);
        GatewayFindsStale(game);

        // Act
        var endedCount = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(0, endedCount);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenGameIsNotFound_LeavesIt()
    {
        // Arrange
        var missingId = Guid.NewGuid();
        _gateway.Setup(g => g.GetStaleGameIdsAsync(It.IsAny<TimeSpan>())).ReturnsAsync([missingId]);
        _gateway.Setup(g => g.GetGameByIdAsync(missingId)).ReturnsAsync((Game?)null);

        // Act
        var endedCount = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(0, endedCount);
        _gateway.Verify(g => g.AbandonGameAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenOneGameFails_StillEndsTheRest()
    {
        // Arrange
        var failing = NewStoredGame(stillWaiting: true);
        _gateway.Setup(g => g.AbandonGameAsync(failing.Object)).ThrowsAsync(new InvalidOperationException());
        var working = NewStoredGame(stillWaiting: true);
        GatewayFindsStale(failing, working);

        // Act
        var endedCount = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(1, endedCount);
        _gameNotifier.Verify(n => n.SendGameStateAsync(working.Object), Times.Once);
    }
}
