using System.Security.Claims;
using ChessApp.Api.Controllers.Responses;
using ChessApp.Api.Hubs;
using ChessApp.Api.Hubs.Responses;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using ChessApp.Api.UseCases.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ChessApp.Api.Tests.Hubs;

public class GameHubTests
{
    private readonly Mock<IConnectToGameUseCase> _connectToGameUseCase = new();
    private readonly Mock<ISendMoveUseCase> _sendMoveUseCase = new();
    private readonly Mock<IResignUseCase> _resignUseCase = new();
    private readonly Mock<IAbortGameUseCase> _abortGameUseCase = new();
    private readonly Mock<IConfirmGameEndUseCase> _confirmGameEndUseCase = new();
    private readonly Mock<IOfferDrawUseCase> _offerDrawUseCase = new();
    private readonly Mock<IAcceptDrawUseCase> _acceptDrawUseCase = new();
    private readonly Mock<IRejectDrawUseCase> _rejectDrawUseCase = new();
    private readonly Mock<IWithdrawDrawUseCase> _withdrawDrawUseCase = new();

    // What SignalR normally gives a hub: the caller's connection and user, the
    // groups, and the clients to send to.
    private readonly Mock<HubCallerContext> _context = new();
    private readonly Mock<IGroupManager> _groups = new();
    private readonly Mock<IHubCallerClients> _clients = new();
    private readonly Mock<ISingleClientProxy> _caller = new();

    private readonly Guid _playerId = Guid.NewGuid();
    private const string ConnectionId = "connection-1";
    private const string AMove = "{e2 - e4}";

    private GameHub NewHub()
    {
        // The guest's id, as the auth handler puts it on the user.
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, _playerId.ToString())], "Guest"));
        _context.Setup(c => c.User).Returns(user);
        _context.Setup(c => c.ConnectionId).Returns(ConnectionId);
        _clients.Setup(c => c.Caller).Returns(_caller.Object);

        return new GameHub(
            NullLogger<GameHub>.Instance,
            _connectToGameUseCase.Object,
            _sendMoveUseCase.Object,
            _confirmGameEndUseCase.Object,
            _resignUseCase.Object,
            _abortGameUseCase.Object,
            _offerDrawUseCase.Object,
            _acceptDrawUseCase.Object,
            _rejectDrawUseCase.Object,
            _withdrawDrawUseCase.Object)
        {
            Context = _context.Object,
            Groups = _groups.Object,
            Clients = _clients.Object,
        };
    }

    // ConnectToGame

    [Fact]
    public async Task ConnectToGame_WhenGameNotFound_ThrowsNotFound()
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _connectToGameUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new ConnectToGameResult(null, ConnectToGameError.NotFound));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().ConnectToGame(gameId));

        // Assert
        Assert.Equal("not_found", exception.Message);
    }

    [Fact]
    public async Task ConnectToGame_WhenAccessDenied_ThrowsAccessDenied()
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _connectToGameUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new ConnectToGameResult(null, ConnectToGameError.AccessDenied));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().ConnectToGame(gameId));

        // Assert
        Assert.Equal("access_denied", exception.Message);
    }

    [Fact]
    public async Task ConnectToGame_WhenGameFound_AddsConnectionToTheGamesGroup()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _connectToGameUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new ConnectToGameResult(game, null));

        // Act
        await NewHub().ConnectToGame(game.Id);

        // Assert
        _groups.Verify(g => g.AddToGroupAsync(
            ConnectionId, $"game:{game.Id}", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConnectToGame_WhenGameFound_SendsTheCallerTheirGameState()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _connectToGameUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new ConnectToGameResult(game, null));
        var expected = GameStateResponseFactory.Create(game);

        // Act
        await NewHub().ConnectToGame(game.Id);

        // Assert
        _caller.Verify(c => c.SendCoreAsync(
            "GameState",
            It.Is<object?[]>(args => args.Length == 1 && Equals(args[0], expected)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // SendMove

    [Theory]
    [InlineData(SendMoveError.NotFound, "not_found")]
    [InlineData(SendMoveError.AccessDenied, "access_denied")]
    [InlineData(SendMoveError.GameNotActive, "game_not_active")]
    [InlineData(SendMoveError.StaleMove, "stale_move")]
    [InlineData(SendMoveError.NotYourTurn, "not_your_turn")]
    [InlineData(SendMoveError.OutOfTime, "out_of_time")]
    [InlineData(SendMoveError.IllegalMove, "illegal_move")]
    public async Task SendMove_WhenUseCaseReturnsAnError_ThrowsTheMatchingMessage(
        SendMoveError error, string expectedMessage)
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _sendMoveUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId, 1, AMove))
            .ReturnsAsync(new SendMoveResult(null, error));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(
            () => NewHub().SendMove(gameId, 1, AMove));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
    }

    [Fact]
    public async Task SendMove_WhenMoveRepeated_CompletesWithoutAnError()
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _sendMoveUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId, 1, AMove))
            .ReturnsAsync(new SendMoveResult(null, SendMoveError.RepeatedMove));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().SendMove(gameId, 1, AMove));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task SendMove_WhenMoveValid_CompletesWithoutAnError()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _sendMoveUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id, 1, AMove))
            .ReturnsAsync(new SendMoveResult(game, null));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().SendMove(game.Id, 1, AMove));

        // Assert
        Assert.Null(exception);
        _sendMoveUseCase.Verify(u => u.ExecuteAsync(_playerId, game.Id, 1, AMove), Times.Once);
    }

    // ConfirmGameEnd

    [Theory]
    [InlineData(ConfirmGameEndError.NotFound, "not_found")]
    [InlineData(ConfirmGameEndError.AccessDenied, "access_denied")]
    public async Task ConfirmGameEnd_WhenUseCaseReturnsAnError_ThrowsTheMatchingMessage(
        ConfirmGameEndError error, string expectedMessage)
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _confirmGameEndUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new ConfirmGameEndResult(null, error));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().ConfirmGameEnd(gameId));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
    }

    [Fact]
    public async Task ConfirmGameEnd_WhenNoError_CompletesWithoutAnError()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _confirmGameEndUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new ConfirmGameEndResult(game, null));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().ConfirmGameEnd(game.Id));

        // Assert
        Assert.Null(exception);
        _confirmGameEndUseCase.Verify(u => u.ExecuteAsync(_playerId, game.Id), Times.Once);
    }

    // Resign

    [Fact]
    public async Task Resign_WhenSuccessful_CompletesWithoutAnError()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _resignUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new ResignResult(game, null));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().Resign(game.Id));

        // Assert
        Assert.Null(exception);
        _resignUseCase.Verify(u => u.ExecuteAsync(_playerId, game.Id), Times.Once);
    }

    [Theory]
    [InlineData(ResignError.NotFound, "not_found")]
    [InlineData(ResignError.AccessDenied, "access_denied")]
    [InlineData(ResignError.GameNotActive, "game_not_active")]
    public async Task Resign_WhenUseCaseReturnsAnError_ThrowsTheMatchingMessage(
        ResignError error, string expectedMessage)
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _resignUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new ResignResult(null, error));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().Resign(gameId));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
    }

    // AbortGame

    [Fact]
    public async Task AbortGame_WhenSuccessful_CompletesWithoutAnError()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _abortGameUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new AbortGameResult(game, null));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().AbortGame(game.Id));

        // Assert
        Assert.Null(exception);
        _abortGameUseCase.Verify(u => u.ExecuteAsync(_playerId, game.Id), Times.Once);
    }

    [Theory]
    [InlineData(AbortGameError.NotFound, "not_found")]
    [InlineData(AbortGameError.AccessDenied, "access_denied")]
    [InlineData(AbortGameError.GameNotWaiting, "game_not_waiting")]
    public async Task AbortGame_WhenUseCaseReturnsAnError_ThrowsTheMatchingMessage(
        AbortGameError error, string expectedMessage)
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _abortGameUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new AbortGameResult(null, error));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().AbortGame(gameId));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
    }

    // OfferDraw

    [Fact]
    public async Task OfferDraw_WhenSuccessful_CompletesWithoutAnError()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _offerDrawUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new OfferDrawResult(game, null));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().OfferDraw(game.Id));

        // Assert
        Assert.Null(exception);
        _offerDrawUseCase.Verify(u => u.ExecuteAsync(_playerId, game.Id), Times.Once);
    }

    [Theory]
    [InlineData(OfferDrawError.NotFound, "not_found")]
    [InlineData(OfferDrawError.AccessDenied, "access_denied")]
    [InlineData(OfferDrawError.GameNotActive, "game_not_active")]
    [InlineData(OfferDrawError.OfferAlreadyPending, "offer_already_pending")]
    public async Task OfferDraw_WhenUseCaseReturnsAnError_ThrowsTheMatchingMessage(
        OfferDrawError error, string expectedMessage)
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _offerDrawUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new OfferDrawResult(null, error));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().OfferDraw(gameId));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
    }

    // AcceptDraw

    [Fact]
    public async Task AcceptDraw_WhenSuccessful_CompletesWithoutAnError()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _acceptDrawUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new AcceptDrawResult(game, null));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().AcceptDraw(game.Id));

        // Assert
        Assert.Null(exception);
        _acceptDrawUseCase.Verify(u => u.ExecuteAsync(_playerId, game.Id), Times.Once);
    }

    [Theory]
    [InlineData(AcceptDrawError.NotFound, "not_found")]
    [InlineData(AcceptDrawError.AccessDenied, "access_denied")]
    [InlineData(AcceptDrawError.GameNotActive, "game_not_active")]
    [InlineData(AcceptDrawError.NoPendingOffer, "no_pending_offer")]
    public async Task AcceptDraw_WhenUseCaseReturnsAnError_ThrowsTheMatchingMessage(
        AcceptDrawError error, string expectedMessage)
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _acceptDrawUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new AcceptDrawResult(null, error));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().AcceptDraw(gameId));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
    }

    // RejectDraw

    [Fact]
    public async Task RejectDraw_WhenSuccessful_CompletesWithoutAnError()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _rejectDrawUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new RejectDrawResult(game, null));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().RejectDraw(game.Id));

        // Assert
        Assert.Null(exception);
        _rejectDrawUseCase.Verify(u => u.ExecuteAsync(_playerId, game.Id), Times.Once);
    }

    [Theory]
    [InlineData(RejectDrawError.NotFound, "not_found")]
    [InlineData(RejectDrawError.AccessDenied, "access_denied")]
    [InlineData(RejectDrawError.GameNotActive, "game_not_active")]
    [InlineData(RejectDrawError.NoPendingOffer, "no_pending_offer")]
    public async Task RejectDraw_WhenUseCaseReturnsAnError_ThrowsTheMatchingMessage(
        RejectDrawError error, string expectedMessage)
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _rejectDrawUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new RejectDrawResult(null, error));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().RejectDraw(gameId));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
    }

    // WithdrawDraw

    [Fact]
    public async Task WithdrawDraw_WhenSuccessful_CompletesWithoutAnError()
    {
        // Arrange
        var game = new Game(_playerId, PieceColour.White);
        _withdrawDrawUseCase.Setup(u => u.ExecuteAsync(_playerId, game.Id))
            .ReturnsAsync(new WithdrawDrawResult(game, null));

        // Act
        var exception = await Record.ExceptionAsync(() => NewHub().WithdrawDraw(game.Id));

        // Assert
        Assert.Null(exception);
        _withdrawDrawUseCase.Verify(u => u.ExecuteAsync(_playerId, game.Id), Times.Once);
    }

    [Theory]
    [InlineData(WithdrawDrawError.NotFound, "not_found")]
    [InlineData(WithdrawDrawError.AccessDenied, "access_denied")]
    [InlineData(WithdrawDrawError.GameNotActive, "game_not_active")]
    [InlineData(WithdrawDrawError.NoPendingOffer, "no_pending_offer")]
    public async Task WithdrawDraw_WhenUseCaseReturnsAnError_ThrowsTheMatchingMessage(
        WithdrawDrawError error, string expectedMessage)
    {
        // Arrange
        var gameId = Guid.NewGuid();
        _withdrawDrawUseCase.Setup(u => u.ExecuteAsync(_playerId, gameId))
            .ReturnsAsync(new WithdrawDrawResult(null, error));

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().WithdrawDraw(gameId));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
    }
}
