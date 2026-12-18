using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

public class JoinQueueUseCaseTests
{
    private readonly Mock<IQueueGateway> _queue = new();
    private readonly Mock<IGamesGateway> _games = new();
    private readonly Mock<IQueueNotifier> _queueNotifier = new();
    private readonly Mock<IQueuePresence> _queuePresence = new();

    private readonly Guid _playerId = Guid.NewGuid();

    private JoinQueueUseCase NewUseCase() => new(_queue.Object, _games.Object, _queueNotifier.Object, _queuePresence.Object);

    [Fact]
    public async Task Execute_WhenNotInQueue_AddsPlayerAndReturnsNoError()
    {
        // Arrange
        _queue.Setup(q => q.AddAsync(_playerId)).ReturnsAsync(true);

        // Act
        var error = await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        Assert.Null(error);
        _queue.Verify(q => q.AddAsync(_playerId), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenNotInQueue_SendsQueueUpdatedWithTheNewCount()
    {
        // Arrange
        _queue.Setup(q => q.AddAsync(_playerId)).ReturnsAsync(true);
        _queue.Setup(q => q.CountAsync()).ReturnsAsync(3);

        // Act
        await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        _queueNotifier.Verify(n => n.SendQueueUpdatedAsync(3), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenPlayerHasActiveGame_ReturnsAlreadyInGameError()
    {
        // Arrange
        _games.Setup(g => g.HasActiveGameAsync(_playerId)).ReturnsAsync(true);

        // Act
        var error = await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        Assert.Equal(JoinQueueError.AlreadyInGame, error);
    }

    [Fact]
    public async Task Execute_WhenAlreadyInQueue_ReturnsAlreadyInQueueError()
    {
        // Arrange
        _queue.Setup(q => q.AddAsync(_playerId)).ReturnsAsync(false);

        // Act
        var error = await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        Assert.Equal(JoinQueueError.AlreadyInQueue, error);
    }

    [Fact]
    public async Task Execute_WhenAlreadyInQueue_DoesNotSendNotification()
    {
        // Arrange
        _queue.Setup(q => q.AddAsync(_playerId)).ReturnsAsync(false);

        // Act
        await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        _queueNotifier.Verify(n => n.SendQueueUpdatedAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenNotInQueue_AddsPlayerToPresence()
    {
        // Arrange
        _queue.Setup(q => q.AddAsync(_playerId)).ReturnsAsync(true);

        // Act
        await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        _queuePresence.Verify(p => p.Add(_playerId), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenAlreadyInQueue_StillAddsPlayerToPresence()
    {
        // Arrange
        _queue.Setup(q => q.AddAsync(_playerId)).ReturnsAsync(false);

        // Act
        await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        _queuePresence.Verify(p => p.Add(_playerId), Times.Once);
    }
}
