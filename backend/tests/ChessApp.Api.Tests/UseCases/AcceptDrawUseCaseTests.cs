using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

// Game's rule checks (IsParticipant, IsGameActive) are mocked here, and their own logic is
// tested in GameTests. A check that a test doesn't set up returns false.
public class AcceptDrawUseCaseTests
{
    private readonly Mock<IGamesGateway> _gamesGateway = new();
    private readonly Mock<IDrawOffersGateway> _drawOffersGateway = new();
    // TimeProvider's GetUtcNow is virtual, so Moq can fix the current time.
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly Mock<IGameNotifier> _gameNotifier = new();

    private readonly Guid _white = Guid.NewGuid();
    private readonly Guid _black = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private AcceptDrawUseCase NewUseCase()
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

    private void VerifyNothingAccepted() =>
        _drawOffersGateway.Verify(g => g.AcceptAsync(It.IsAny<DrawOffer>(), It.IsAny<Game>(), It.IsAny<DateTime>()), Times.Never);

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
        Assert.Equal(AcceptDrawError.NotFound, result.Error);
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
        Assert.Equal(AcceptDrawError.AccessDenied, result.Error);
        VerifyNothingAccepted();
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
        Assert.Equal(AcceptDrawError.GameNotActive, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        VerifyNothingAccepted();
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
        Assert.Equal(AcceptDrawError.NoPendingOffer, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        VerifyNothingAccepted();
    }

    [Fact]
    public async Task Execute_WhenOfferNotPending_ReturnsNoPendingOfferErrorAndSendsCallerTheState()
    {
        // Arrange: the offer was withdrawn already.
        var offer = new DrawOffer(Guid.NewGuid(), _black, _now) { Status = DrawOfferStatus.Withdrawn };
        var game = NewActiveGameMock(offer);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(AcceptDrawError.NoPendingOffer, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(game.Object, _white), Times.Once);
        VerifyNothingAccepted();
    }

    [Fact]
    public async Task Execute_WhenPlayerMadeTheOffer_ReturnsAccessDeniedError()
    {
        // Arrange: only the opponent can accept.
        var offer = new DrawOffer(Guid.NewGuid(), _white, _now);
        var game = NewActiveGameMock(offer);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(AcceptDrawError.AccessDenied, result.Error);
        game.Verify(g => g.DrawByAgreement(It.IsAny<DateTime>()), Times.Never);
        VerifyNothingAccepted();
    }

    [Fact]
    public async Task Execute_WhenOfferClosedSinceRead_ReturnsNoPendingOfferErrorAndSendsCallerTheStoredState()
    {
        // Arrange: the offer was pending when read, but a move rejected it before the save.
        var offer = new DrawOffer(Guid.NewGuid(), _black, _now);
        var game = NewActiveGameMock(offer);
        var stored = new Mock<Game>(_white, PieceColour.White, null);
        stored.Setup(g => g.IsGameActive()).Returns(true);
        _gamesGateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored.Object);
        _drawOffersGateway.Setup(g => g.AcceptAsync(offer, game.Object, _now)).ReturnsAsync(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(AcceptDrawError.NoPendingOffer, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored.Object, _white), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenGameFinishedSinceRead_ReturnsGameNotActiveErrorAndSendsCallerTheStoredState()
    {
        // Arrange: the game was active when read, but finished before the save.
        var offer = new DrawOffer(Guid.NewGuid(), _black, _now);
        var game = NewActiveGameMock(offer);
        var stored = new Mock<Game>(_white, PieceColour.White, null);
        stored.Setup(g => g.IsGameActive()).Returns(false);
        _gamesGateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored.Object);
        _drawOffersGateway.Setup(g => g.AcceptAsync(offer, game.Object, _now)).ReturnsAsync(false);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(AcceptDrawError.GameNotActive, result.Error);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored.Object, _white), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenValid_DrawsGameAndSendsBothPlayersTheStoredState()
    {
        // Arrange
        var offer = new DrawOffer(Guid.NewGuid(), _black, _now);
        var game = NewActiveGameMock(offer);
        var stored = new Game(_white, PieceColour.White);
        _gamesGateway.SetupSequence(g => g.GetGameByIdAsync(game.Object.Id))
            .ReturnsAsync(game.Object)
            .ReturnsAsync(stored);
        _drawOffersGateway.Setup(g => g.AcceptAsync(offer, game.Object, _now)).ReturnsAsync(true);

        // Act
        var result = await NewUseCase().ExecuteAsync(_white, game.Object.Id);

        // Assert
        Assert.Null(result.Error);
        Assert.Same(stored, result.Game);
        game.Verify(g => g.DrawByAgreement(_now), Times.Once);
        _drawOffersGateway.Verify(g => g.AcceptAsync(offer, game.Object, _now), Times.Once);
        _gameNotifier.Verify(n => n.SendGameStateAsync(stored), Times.Once);
    }
}
