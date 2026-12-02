using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Game's rule checks (IsParticipant, IsGameActive) are mocked here, and their own logic is
// tested in GameTests. A check that a test doesn't set up returns false.
public class ResignUseCaseTests
{
    private readonly Mock<IGamesGateway> _gateway = new();
    // TimeProvider's GetUtcNow is virtual, so Moq can fix the current time.
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly Mock<IGameNotifier> _gameNotifier = new();

    private readonly Guid _white = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private ResignUseCase NewUseCase()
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
        var result = await NewUseCase().ExecuteAsync(_white, gameId);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(ResignError.NotFound, result.Error);
    }

    [Fact]
    public async Task Execute_WhenPlayerNotInGame_ReturnsAccessDeniedError()
    {
        // Arrange
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Setup(g => g.IsParticipant(_white)).Returns(false);
        _gateway.Setup(g => g.GetGameByIdAsync(game.Object.Id)).ReturnsAsync(game.Object);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(ResignError.AccessDenied, result.Error);
        game.Verify(g => g.Resign(It.IsAny<PieceColour>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenGameNotActive_ReturnsGameNotActiveErrorAndSendsCallerTheState()
    {
        // Arrange
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Setup(g => g.IsParticipant(_white)).Returns(true);
        game.Setup(g => g.IsGameActive()).Returns(false);
        _gateway.Setup(g => g.GetGameByIdAsync(game.Object.Id)).ReturnsAsync(game.Object);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(ResignError.GameNotActive, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        game.Verify(g => g.Resign(It.IsAny<PieceColour>(), It.IsAny<DateTime>()), Times.Never);
        _gateway.Verify(g => g.CompleteGameAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenGameCompletedSinceRead_ReturnsGameNotActiveErrorAndSendsCallerTheStoredState()
    {
        // Arrange: the game was active when read, but the save finds it already completed.
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Setup(g => g.IsParticipant(_white)).Returns(true);
        game.Setup(g => g.IsGameActive()).Returns(true);
        var stored = new Game(_white, PieceColour.White);
        _gateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored);
        _gateway.Setup(g => g.CompleteGameAsync(game.Object)).ReturnsAsync(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(ResignError.GameNotActive, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored, _white), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenPlayerResigns_CompletesTheGameAndSendsBothPlayersTheStoredState()
    {
        // Arrange: the opponent moved since the read, so the stored game is a different one.
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Setup(g => g.IsParticipant(_white)).Returns(true);
        game.Setup(g => g.IsGameActive()).Returns(true);
        var stored = new Game(_white, PieceColour.White);
        _gateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored);
        _gateway.Setup(g => g.CompleteGameAsync(game.Object)).ReturnsAsync(true);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        Assert.Same(stored, result.Game);
        game.Verify(g => g.Resign(PieceColour.White, _now), Times.Once);
        _gateway.Verify(g => g.CompleteGameAsync(game.Object), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored), Times.Once);
    }
}
