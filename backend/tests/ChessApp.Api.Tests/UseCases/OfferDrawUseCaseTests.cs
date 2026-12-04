using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Game's rule checks (IsParticipant, IsGameActive) are mocked here, and their own logic is
// tested in GameTests. A check that a test doesn't set up returns false.
public class OfferDrawUseCaseTests
{
    private readonly Mock<IGamesGateway> _gamesGateway = new();
    private readonly Mock<IDrawOffersGateway> _drawOffersGateway = new();
    // TimeProvider's GetUtcNow is virtual, so Moq can fix the current time.
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly Mock<IGameNotifier> _gameNotifier = new();

    private readonly Guid _white = Guid.NewGuid();
    private readonly Guid _black = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private OfferDrawUseCase NewUseCase()
    {
        _timeProvider.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(_now));
        return new(_gamesGateway.Object, _drawOffersGateway.Object, _timeProvider.Object, _gameNotifier.Object);
    }

    private Mock<Game> NewActiveGameMock()
    {
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Setup(g => g.IsParticipant(_white)).Returns(true);
        game.Setup(g => g.IsGameActive()).Returns(true);
        _gamesGateway.Setup(g => g.GetGameByIdAsync(game.Object.Id)).ReturnsAsync(game.Object);
        return game;
    }

    [Fact]
    public async Task Execute_WhenGameNotFound_ReturnsNotFoundError()
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _gamesGateway.Setup(g => g.GetGameByIdAsync(gameId)).ReturnsAsync((Game?)null);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, gameId);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(OfferDrawError.NotFound, result.Error);
    }

    [Fact]
    public async Task Execute_WhenPlayerNotInGame_ReturnsAccessDeniedError()
    {
        // Arrange
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Setup(g => g.IsParticipant(_white)).Returns(false);
        _gamesGateway.Setup(g => g.GetGameByIdAsync(game.Object.Id)).ReturnsAsync(game.Object);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(OfferDrawError.AccessDenied, result.Error);
        _drawOffersGateway.Verify(g => g.CreateAsync(It.IsAny<DrawOffer>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenGameNotActive_ReturnsGameNotActiveErrorAndSendsCallerTheState()
    {
        // Arrange
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Setup(g => g.IsParticipant(_white)).Returns(true);
        game.Setup(g => g.IsGameActive()).Returns(false);
        _gamesGateway.Setup(g => g.GetGameByIdAsync(game.Object.Id)).ReturnsAsync(game.Object);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(OfferDrawError.GameNotActive, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        _drawOffersGateway.Verify(g => g.CreateAsync(It.IsAny<DrawOffer>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenLatestOfferIsPending_ReturnsOfferAlreadyPendingErrorAndSendsCallerTheState()
    {
        // Arrange
        var game = NewActiveGameMock();
        game.Object.LatestDrawOffer = new DrawOffer(game.Object.Id, _black, _now);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(OfferDrawError.OfferAlreadyPending, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        _drawOffersGateway.Verify(g => g.CreateAsync(It.IsAny<DrawOffer>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenOfferCreatedByOpponentSinceRead_ReturnsOfferAlreadyPendingErrorAndSendsCallerTheStoredState()
    {
        // Arrange: no pending offer when read, but the save finds one.
        var game = NewActiveGameMock();
        var stored = new Game(_white, PieceColour.White);
        _gamesGateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored);
        _drawOffersGateway.Setup(g => g.CreateAsync(It.IsAny<DrawOffer>())).ReturnsAsync(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(OfferDrawError.OfferAlreadyPending, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored, _white), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenValid_CreatesOfferAndSendsBothPlayersTheStoredState()
    {
        // Arrange
        var game = NewActiveGameMock();
        var stored = new Game(_white, PieceColour.White);
        _gamesGateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored);
        _drawOffersGateway.Setup(g => g.CreateAsync(It.IsAny<DrawOffer>())).ReturnsAsync(true);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        Assert.Same(stored, result.Game);
        _drawOffersGateway.Verify(g => g.CreateAsync(It.Is<DrawOffer>(o =>
            o.GameId == game.Object.Id
            && o.OfferedById == _white
            && o.CreatedAt == _now
            && o.Status == DrawOfferStatus.Pending)), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored), Times.Once);
    }
}
