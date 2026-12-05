using ChessApp.Api.Gateways;
using ChessApp.Api.Models;

namespace ChessApp.Api.Tests.Gateways;

[Collection(PostgresCollection.Name)]
public class QueueGatewayTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;

    public QueueGatewayTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    public Task InitializeAsync() => _postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // Each call gets its own context, like separate requests would.
    private QueueGateway NewGateway() => new(_postgres.CreateContext());

    private GamesGateway NewGamesGateway() => new(_postgres.CreateContext(), TimeProvider.System);

    // Adds the players in order, so the first one has the lowest id.
    private async Task SeedQueueAsync(params Guid[] playerIds)
    {
        foreach (var playerId in playerIds)
        {
            await NewGateway().AddAsync(playerId);
        }
    }

    // AddAsync

    [Fact]
    public async Task AddAsync_WhenNotInQueue_AddsPlayer()
    {
        // Arrange
        var playerId = Guid.NewGuid();

        // Act
        var added = await NewGateway().AddAsync(playerId);

        // Assert
        Assert.True(added);
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();
        Assert.Equal([playerId], waiting);
    }

    [Fact]
    public async Task AddAsync_WhenAlreadyInQueue_ReturnsFalse()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        await SeedQueueAsync(playerId);

        // Act
        var added = await NewGateway().AddAsync(playerId);

        // Assert: they are still in the queue once.
        Assert.False(added);
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();
        Assert.Equal([playerId], waiting);
    }

    // RemoveAsync

    [Fact]
    public async Task RemoveAsync_WhenInQueue_RemovesPlayer()
    {
        // Arrange
        var leaving = Guid.NewGuid();
        var staying = Guid.NewGuid();
        await SeedQueueAsync(leaving, staying);

        // Act
        var removed = await NewGateway().RemoveAsync(leaving);

        // Assert
        Assert.True(removed);
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();
        Assert.Equal([staying], waiting);
    }

    [Fact]
    public async Task RemoveAsync_WhenNotInQueue_ReturnsFalse()
    {
        // Arrange
        var waitingPlayer = Guid.NewGuid();
        await SeedQueueAsync(waitingPlayer);

        // Act
        var removed = await NewGateway().RemoveAsync(Guid.NewGuid());

        // Assert
        Assert.False(removed);
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();
        Assert.Equal([waitingPlayer], waiting);
    }

    // GetWaitingPlayerIdsAsync

    [Fact]
    public async Task GetWaitingPlayerIdsAsync_WhenPlayersWaiting_ReturnsOldestFirst()
    {
        // Arrange
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        await SeedQueueAsync(first, second, third);

        // Act
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();

        // Assert
        Assert.Equal([first, second, third], waiting);
    }

    [Fact]
    public async Task GetWaitingPlayerIdsAsync_WhenNoPlayers_ReturnsEmptyList()
    {
        // Arrange: nothing in the queue.

        // Act
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();

        // Assert
        Assert.Empty(waiting);
    }

    // CountAsync

    [Fact]
    public async Task CountAsync_ReturnsNumberOfPlayersInQueue()
    {
        // Arrange
        await SeedQueueAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        // Act
        var count = await NewGateway().CountAsync();

        // Assert
        Assert.Equal(3, count);
    }

    // ClearAsync

    [Fact]
    public async Task ClearAsync_EmptiesQueue()
    {
        // Arrange
        await SeedQueueAsync(Guid.NewGuid(), Guid.NewGuid());

        // Act
        await NewGateway().ClearAsync();

        // Assert
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();
        Assert.Empty(waiting);
    }

    // CreateMatchAsync

    [Fact]
    public async Task CreateMatchAsync_WhenBothPlayersInQueue_RemovesThemAndSavesGame()
    {
        // Arrange: a third player is waiting too and should be left alone.
        var whiteId = Guid.NewGuid();
        var blackId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        await SeedQueueAsync(whiteId, blackId, otherId);
        var game = new Game(whiteId, PieceColour.White)
        {
            BlackClientId = blackId,
            Status = GameStatus.WaitingForFirstMove,
        };

        // Act
        var created = await NewGateway().CreateMatchAsync(game);

        // Assert
        Assert.True(created);
        var stored = await NewGamesGateway().GetGameByIdAsync(game.Id);
        Assert.NotNull(stored);
        Assert.Equal(whiteId, stored.WhiteClientId);
        Assert.Equal(blackId, stored.BlackClientId);
        Assert.Equal(GameStatus.WaitingForFirstMove, stored.Status);
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();
        Assert.Equal([otherId], waiting);
    }

    [Fact]
    public async Task CreateMatchAsync_WhenAPlayerIsNoLongerInQueue_ReturnsFalseAndSavesNothing()
    {
        // Arrange: black left the queue after it was read.
        var whiteId = Guid.NewGuid();
        var blackId = Guid.NewGuid();
        await SeedQueueAsync(whiteId);
        var game = new Game(whiteId, PieceColour.White)
        {
            BlackClientId = blackId,
            Status = GameStatus.WaitingForFirstMove,
        };

        // Act
        var created = await NewGateway().CreateMatchAsync(game);

        // Assert: no game, and white is still waiting.
        Assert.False(created);
        Assert.Null(await NewGamesGateway().GetGameByIdAsync(game.Id));
        var waiting = await NewGateway().GetWaitingPlayerIdsAsync();
        Assert.Equal([whiteId], waiting);
    }
}
