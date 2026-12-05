using System.Text.Json;
using ChessApp.Api.Gateways;
using ChessApp.Api.Hubs;
using Microsoft.AspNetCore.SignalR;
using Moq;

namespace ChessApp.Api.Tests.Gateways;

public class QueueNotifierTests
{
    // IHubContext -> Clients -> User(id) or All -> SendCoreAsync(...). SendAsync is an
    // extension method that calls SendCoreAsync, so verify SendCoreAsync.
    private readonly Mock<IHubContext<QueueHub>> _hubContext = new();
    private readonly Mock<IHubClients> _clients = new();
    private readonly Mock<IClientProxy> _client = new();

    private QueueNotifier NewNotifier()
    {
        _hubContext.Setup(h => h.Clients).Returns(_clients.Object);
        return new(_hubContext.Object);
    }

    // The messages are anonymous types, so compare what they look like as JSON.
    private static bool IsJson(object?[] args, string expected) =>
        args.Length == 1 && JsonSerializer.Serialize(args[0]) == expected;

    [Fact]
    public async Task SendMatchFoundAsync_SendsTheGameIdToThatPlayerOnly()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        _clients.Setup(c => c.User(playerId.ToString())).Returns(_client.Object);

        // Act
        await NewNotifier().SendMatchFoundAsync(playerId, gameId);

        // Assert
        _clients.Verify(c => c.User(It.IsAny<string>()), Times.Once);
        _client.Verify(c => c.SendCoreAsync(
            "MatchFound",
            It.Is<object?[]>(args => IsJson(args, $$"""{"gameId":"{{gameId}}"}""")),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SendQueueUpdatedAsync_SendsThePlayerCountToEveryone()
    {
        // Arrange
        _clients.Setup(c => c.All).Returns(_client.Object);

        // Act
        await NewNotifier().SendQueueUpdatedAsync(4);

        // Assert
        _client.Verify(c => c.SendCoreAsync(
            "QueueUpdated",
            It.Is<object?[]>(args => IsJson(args, """{"playersWaiting":4}""")),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
