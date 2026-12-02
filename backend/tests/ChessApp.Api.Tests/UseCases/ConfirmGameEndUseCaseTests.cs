using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Game's IsParticipant and TryCompleteByTimeOut are mocked here, and their own logic
// is tested in GameTests.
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

    // A game with white calling, and the clock fixed at Now. The gateway returns it.
    // Tests set whether it times out.
    private Mock<Game> NewGame()
    {
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Object.BlackClientId = _black;
        game.Setup(g => g.IsParticipant(_white)).Returns(true);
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
        var game = NewGame();
        game.Setup(g => g.TryCompleteByTimeOut(Now.UtcDateTime)).Returns(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        _gateway.Verify(g => g.SaveMoveAsync(It.IsAny<Game>(), It.IsAny<int>()), Times.Never);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenTimedOut_CompletesAndSavesTheGame()
    {
        // Arrange
        var game = NewGame();
        game.Setup(g => g.TryCompleteByTimeOut(Now.UtcDateTime)).Returns(true);
        _gateway.Setup(g => g.SaveMoveAsync(game.Object, 1)).ReturnsAsync(true);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        game.Verify(g => g.TryCompleteByTimeOut(Now.UtcDateTime), Times.Once);
        _gateway.Verify(g => g.SaveMoveAsync(game.Object, 1), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenTimedOut_SendsGameState()
    {
        // Arrange
        var game = NewGame();
        game.Setup(g => g.TryCompleteByTimeOut(Now.UtcDateTime)).Returns(true);
        _gateway.Setup(g => g.SaveMoveAsync(game.Object, 1)).ReturnsAsync(true);

        // Act
        await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenTimedOut_ButGameAlreadyChanged_ReturnsNoErrorAndSendsNothing()
    {
        // Arrange
        var game = NewGame();
        game.Setup(g => g.TryCompleteByTimeOut(Now.UtcDateTime)).Returns(true);
        _gateway.Setup(g => g.SaveMoveAsync(game.Object, 1)).ReturnsAsync(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>(), It.IsAny<Guid>()), Times.Never);
    }
}
