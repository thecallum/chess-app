using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Game's rule checks (IsParticipant, IsGameActive) are mocked here, and their own logic is
// tested in GameTests. A check that a test doesn't set up returns false.
public class WithdrawDrawUseCaseTests
{
    private readonly Mock<IGamesGateway> _gamesGateway = new();
    private readonly Mock<IDrawOffersGateway> _drawOffersGateway = new();
    // TimeProvider's GetUtcNow is virtual, so Moq can fix the current time.
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly Mock<IGameNotifier> _gameNotifier = new();

    private readonly Guid _white = Guid.NewGuid();
    private readonly Guid _black = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private WithdrawDrawUseCase NewUseCase()
    {
        _timeProvider.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(_now));
        return new(_gamesGateway.Object, _drawOffersGateway.Object, _timeProvider.Object, _gameNotifier.Object);
    }

    // An active game where white is the caller, with the given latest offer.
    private Mock<Game> NewActiveGameMock(DrawOffer? offer)
    {
        var game = new Mock<Game>(_white, PieceColour.White, null);
        game.Setup(g => g.IsParticipant(_white)).Returns(true);
        game.Setup(g => g.IsGameActive()).Returns(true);
        game.Object.LatestDrawOffer = offer;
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
        Assert.Equal(WithdrawDrawError.NotFound, result.Error);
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
        Assert.Equal(WithdrawDrawError.AccessDenied, result.Error);
        _drawOffersGateway.Verify(g => g.ResolveAsync(It.IsAny<Guid>(), It.IsAny<DrawOfferStatus>(), It.IsAny<DateTime>()), Times.Never);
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
        Assert.Equal(WithdrawDrawError.GameNotActive, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        _drawOffersGateway.Verify(g => g.ResolveAsync(It.IsAny<Guid>(), It.IsAny<DrawOfferStatus>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenGameHasNoOffer_ReturnsNoPendingOfferErrorAndSendsCallerTheState()
    {
        // Arrange
        var game = NewActiveGameMock(offer: null);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(WithdrawDrawError.NoPendingOffer, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        _drawOffersGateway.Verify(g => g.ResolveAsync(It.IsAny<Guid>(), It.IsAny<DrawOfferStatus>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenOfferNotPending_ReturnsNoPendingOfferErrorAndSendsCallerTheState()
    {
        // Arrange: the offer was rejected already.
        var offer = new DrawOffer(Guid.NewGuid(), _white, _now) { Status = DrawOfferStatus.Rejected };
        var game = NewActiveGameMock(offer);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(WithdrawDrawError.NoPendingOffer, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        _drawOffersGateway.Verify(g => g.ResolveAsync(It.IsAny<Guid>(), It.IsAny<DrawOfferStatus>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenPlayerDidNotMakeTheOffer_ReturnsAccessDeniedError()
    {
        // Arrange: only the player who made the offer can withdraw it.
        var offer = new DrawOffer(Guid.NewGuid(), _black, _now);
        var game = NewActiveGameMock(offer);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(WithdrawDrawError.AccessDenied, result.Error);
        _drawOffersGateway.Verify(g => g.ResolveAsync(It.IsAny<Guid>(), It.IsAny<DrawOfferStatus>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenOfferClosedSinceRead_ReturnsNoPendingOfferErrorAndSendsCallerTheStoredState()
    {
        // Arrange: the offer was pending when read, but the update finds it already closed.
        var offer = new DrawOffer(Guid.NewGuid(), _white, _now);
        var game = NewActiveGameMock(offer);
        var stored = new Game(_white, PieceColour.White);
        _gamesGateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored);
        _drawOffersGateway.Setup(g => g.ResolveAsync(offer.Id, DrawOfferStatus.Withdrawn, _now)).ReturnsAsync(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(WithdrawDrawError.NoPendingOffer, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored, _white), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenValid_WithdrawsOfferAndSendsBothPlayersTheStoredState()
    {
        // Arrange
        var offer = new DrawOffer(Guid.NewGuid(), _white, _now);
        var game = NewActiveGameMock(offer);
        var stored = new Game(_white, PieceColour.White);
        _gamesGateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored);
        _drawOffersGateway.Setup(g => g.ResolveAsync(offer.Id, DrawOfferStatus.Withdrawn, _now)).ReturnsAsync(true);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        Assert.Same(stored, result.Game);
        _drawOffersGateway.Verify(g => g.ResolveAsync(offer.Id, DrawOfferStatus.Withdrawn, _now), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored), Times.Once);
    }
}
