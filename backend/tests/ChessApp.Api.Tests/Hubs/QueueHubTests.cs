using System.Security.Claims;
using System.Text.Json;
using ChessApp.Api.Hubs;
using ChessApp.Api.UseCases;
using ChessApp.Api.UseCases.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Moq;

namespace ChessApp.Api.Tests.Hubs;

public class QueueHubTests
{
    private readonly Mock<IJoinQueueUseCase> _joinQueueUseCase = new();
    private readonly Mock<ILeaveQueueUseCase> _leaveQueueUseCase = new();
    private readonly Mock<IGetQueueSizeUseCase> _getQueueSizeUseCase = new();

    // What SignalR normally gives a hub: the caller's user and the clients to send to.
    private readonly Mock<HubCallerContext> _context = new();
    private readonly Mock<IHubCallerClients> _clients = new();
    private readonly Mock<ISingleClientProxy> _caller = new();

    private readonly Guid _playerId = Guid.NewGuid();

    private QueueHub NewHub()
    {
        // The guest's id, as the auth handler puts it on the user.
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, _playerId.ToString())], "Guest"));
        _context.Setup(c => c.User).Returns(user);
        _clients.Setup(c => c.Caller).Returns(_caller.Object);

        return new QueueHub(
            _joinQueueUseCase.Object,
            _leaveQueueUseCase.Object,
            _getQueueSizeUseCase.Object)
        {
            Context = _context.Object,
            Clients = _clients.Object,
        };
    }

    // The message is an anonymous type, so compare what it looks like as JSON.
    private static bool IsJson(object?[] args, string expected) =>
        args.Length == 1 && JsonSerializer.Serialize(args[0]) == expected;

    // OnConnectedAsync

    [Fact]
    public async Task OnConnectedAsync_SendsTheCallerTheCurrentQueueSize()
    {
        // Arrange
        _getQueueSizeUseCase.Setup(u => u.ExecuteAsync()).ReturnsAsync(7);

        // Act
        await NewHub().OnConnectedAsync();

        // Assert
        _caller.Verify(c => c.SendCoreAsync(
            "QueueUpdated",
            It.Is<object?[]>(args => IsJson(args, """{"playersWaiting":7}""")),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // OnDisconnectedAsync

    [Fact]
    public async Task OnDisconnectedAsync_RemovesThePlayerFromTheQueue()
    {
        // Arrange: nothing to set up.

        // Act
        await NewHub().OnDisconnectedAsync(null);

        // Assert
        _leaveQueueUseCase.Verify(u => u.ExecuteAsync(_playerId), Times.Once);
    }

    // JoinQueue

    [Fact]
    public async Task JoinQueue_WhenJoined_AddsThePlayerToTheQueue()
    {
        // Arrange
        _joinQueueUseCase.Setup(u => u.ExecuteAsync(_playerId)).ReturnsAsync((JoinQueueError?)null);

        // Act
        await NewHub().JoinQueue();

        // Assert
        _joinQueueUseCase.Verify(u => u.ExecuteAsync(_playerId), Times.Once);
    }

    [Fact]
    public async Task JoinQueue_WhenAlreadyInQueue_ThrowsAlreadyQueued()
    {
        // Arrange
        _joinQueueUseCase.Setup(u => u.ExecuteAsync(_playerId)).ReturnsAsync(JoinQueueError.AlreadyInQueue);

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().JoinQueue());

        // Assert
        Assert.Equal("already_queued", exception.Message);
    }

    [Fact]
    public async Task JoinQueue_WhenAlreadyInGame_ThrowsAlreadyInGame()
    {
        // Arrange
        _joinQueueUseCase.Setup(u => u.ExecuteAsync(_playerId)).ReturnsAsync(JoinQueueError.AlreadyInGame);

        // Act
        var exception = await Assert.ThrowsAsync<HubException>(() => NewHub().JoinQueue());

        // Assert
        Assert.Equal("already_in_game", exception.Message);
    }

    // LeaveQueue

    [Fact]
    public async Task LeaveQueue_RemovesThePlayerFromTheQueue()
    {
        // Arrange: nothing to set up.

        // Act
        await NewHub().LeaveQueue();

        // Assert
        _leaveQueueUseCase.Verify(u => u.ExecuteAsync(_playerId), Times.Once);
    }
}
