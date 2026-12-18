using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Real games are used here, as the use case reads Status and calls Abandon directly.
public class AbortGameUseCaseTests
{
    private readonly Mock<IGamesGateway> _gateway = new();
    // TimeProvider's GetUtcNow is virtual, so Moq can fix the current time.
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly Mock<IGameNotifier> _gameNotifier = new();

    private readonly Guid _host = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private AbortGameUseCase NewUseCase()
    {
        _timeProvider.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(_now));
        return new(_gateway.Object, _timeProvider.Object, _gameNotifier.Object);
    }

    [Fact]
    public async Task Execute_WhenGameNotFound_ReturnsNotFoundError()
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _gateway.Setup(g => g.GetGameByIdAsync(gameId)).ReturnsAsync((Game?)null);

        // Act
        var result = await NewUseCase().ExecuteAsync(_host, gameId);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(AbortGameError.NotFound, result.Error);
    }

    [Fact]
    public async Task Execute_WhenPlayerNotInGame_ReturnsAccessDeniedError()
    {
        // Arrange
        var game = new Game(_host, PieceColour.White);
        _gateway.Setup(g => g.GetGameByIdAsync(game.Id)).ReturnsAsync(game);

        // Act
        var result = await NewUseCase().ExecuteAsync(Guid.NewGuid(), game.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(AbortGameError.AccessDenied, result.Error);
        _gateway.Verify(g => g.AbandonGameAsync(It.IsAny<Game>()), Times.Never);
    }

    [Theory]
    [InlineData(GameStatus.WaitingForFirstMove)]
    [InlineData(GameStatus.InProgress)]
    [InlineData(GameStatus.Completed)]
    public async Task Execute_WhenGameNotWaitingForOpponent_ReturnsGameNotWaitingErrorAndSendsCallerTheState(
        GameStatus status)
    {
        // Arrange
        var game = new Game(_host, PieceColour.White) { Status = status };
        _gateway.Setup(g => g.GetGameByIdAsync(game.Id)).ReturnsAsync(game);

        // Act
        var result = await NewUseCase().ExecuteAsync(_host, game.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(AbortGameError.GameNotWaiting, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game, _host), Times.Once);
        _gateway.Verify(g => g.AbandonGameAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenOpponentJoinedSinceRead_ReturnsGameNotWaitingErrorAndSendsCallerTheStoredState()
    {
        // Arrange: the game was waiting when read, but the save finds an opponent has joined.
        var game = new Game(_host, PieceColour.White);
        var stored = new Game(_host, PieceColour.White) { Status = GameStatus.WaitingForFirstMove };
        _gateway.SetupSequence(g => g.GetGameByIdAsync(game.Id))
            .ReturnsAsync(game)
            .ReturnsAsync(stored);
        _gateway.Setup(g => g.AbandonGameAsync(game)).ReturnsAsync(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_host, game.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(AbortGameError.GameNotWaiting, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored, _host), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenHostAborts_AbandonsTheGameAndSendsTheStateToBothPlayers()
    {
        // Arrange
        var game = new Game(_host, PieceColour.White);
        _gateway.Setup(g => g.GetGameByIdAsync(game.Id)).ReturnsAsync(game);
        _gateway.Setup(g => g.AbandonGameAsync(game)).ReturnsAsync(true);

        // Act
        var result = await NewUseCase().ExecuteAsync(_host, game.Id);

        // Assert
        Assert.Null(result.Error);
        Assert.Same(game, result.Game);
        Assert.Equal(GameStatus.Completed, game.Status);
        Assert.Equal(GameResult.Abandoned, game.Result);
        Assert.Equal(_now, game.CompletedAt);
        Assert.Null(game.WinningPlayerId);
        _gateway.Verify(g => g.AbandonGameAsync(game), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game), Times.Once);
    }
}
