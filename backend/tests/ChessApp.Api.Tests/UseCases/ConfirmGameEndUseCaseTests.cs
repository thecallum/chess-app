using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Game's checks (IsParticipant, IsGameActive, ColourToMove, CalculateTimeRemaining)
// are mocked here, and their own logic is tested in GameTests.
public class ConfirmGameEndUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IGamesGateway> _gateway = new();
    // TimeProvider's GetUtcNow is virtual, so Moq can fix the current time.
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly Mock<IGameNotifier> _gameNotifier = new();

    private readonly Guid _white = Guid.NewGuid();
    private readonly Guid _black = Guid.NewGuid();

    private ConfirmGameEndUseCase NewUseCase() =>
        new(_gateway.Object, _timeProvider.Object, _gameNotifier.Object);

    // An active game with black to move, white calling, and the clock fixed at Now.
    // The gateway returns it. Tests set black's time remaining.
    private Mock<Game> NewActiveGame()
    {
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Object.BlackClientId = _black;
        game.Setup(g => g.IsParticipant(_white)).Returns(true);
        game.Setup(g => g.IsGameActive()).Returns(true);
        game.Setup(g => g.ColourToMove()).Returns(PieceColour.Black);
        _gateway.Setup(g => g.GetGameByIdAsync(game.Object.Id)).ReturnsAsync(game.Object);
        _timeProvider.Setup(t => t.GetUtcNow()).Returns(Now);
        return game;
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
        Assert.Equal(ConfirmGameEndError.NotFound, result.Error);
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
        Assert.Equal(ConfirmGameEndError.AccessDenied, result.Error);
    }

    [Fact]
    public async Task Execute_WhenNotTimedOut_ReturnsNoErrorAndSendsNothing()
    {
        // Arrange
        var game = NewActiveGame();
        game.Setup(g => g.CalculateTimeRemaining(PieceColour.Black, Now.UtcDateTime)).Returns(1);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        game.Verify(g => g.CompleteByTimeOut(It.IsAny<PieceColour>(), It.IsAny<DateTime>()), Times.Never);
        _gateway.Verify(g => g.SaveAsync(It.IsAny<Game>(), It.IsAny<int>()), Times.Never);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenTimedOut_TimesOutThePlayerToMove()
    {
        // Arrange
        var game = NewActiveGame();
        game.Setup(g => g.CalculateTimeRemaining(PieceColour.Black, Now.UtcDateTime)).Returns(0);
        _gateway.Setup(g => g.SaveAsync(game.Object, 1)).ReturnsAsync(true);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        game.Verify(g => g.CompleteByTimeOut(PieceColour.Black, Now.UtcDateTime), Times.Once);
        _gateway.Verify(g => g.SaveAsync(game.Object, 1), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenTimedOut_SendsGameState()
    {
        // Arrange
        var game = NewActiveGame();
        game.Setup(g => g.CalculateTimeRemaining(PieceColour.Black, Now.UtcDateTime)).Returns(0);
        _gateway.Setup(g => g.SaveAsync(game.Object, 1)).ReturnsAsync(true);

        // Act
        await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenTimedOut_ButGameAlreadyChanged_ReturnsNoErrorAndSendsNothing()
    {
        // Arrange
        var game = NewActiveGame();
        game.Setup(g => g.CalculateTimeRemaining(PieceColour.Black, Now.UtcDateTime)).Returns(0);
        _gateway.Setup(g => g.SaveAsync(game.Object, 1)).ReturnsAsync(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>(), It.IsAny<Guid>()), Times.Never);
    }
}
