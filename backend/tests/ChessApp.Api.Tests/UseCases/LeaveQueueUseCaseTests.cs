using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

public class LeaveQueueUseCaseTests
{
    private readonly Mock<IQueueGateway> _queue = new();
    private readonly Mock<IQueueNotifier> _queueNotifier = new();
    private readonly Mock<IQueuePresence> _queuePresence = new();

    private readonly Guid _playerId = Guid.NewGuid();

    private LeaveQueueUseCase NewUseCase() => new(_queue.Object, _queueNotifier.Object, _queuePresence.Object);

    [Fact]
    public async Task Execute_WhenInQueue_RemovesPlayerAndReturnsTrue()
    {
        // Arrange
        _queue.Setup(q => q.RemoveAsync(_playerId)).ReturnsAsync(true);

        // Act
        var left = await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        Assert.True(left);
        _queue.Verify(q => q.RemoveAsync(_playerId), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenInQueue_SendsQueueUpdatedWithTheNewCount()
    {
        // Arrange
        _queue.Setup(q => q.RemoveAsync(_playerId)).ReturnsAsync(true);
        _queue.Setup(q => q.CountAsync()).ReturnsAsync(2);

        // Act
        await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        _queueNotifier.Verify(n => n.SendQueueUpdatedAsync(2), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenNotInQueue_ReturnsFalse()
    {
        // Arrange
        _queue.Setup(q => q.RemoveAsync(_playerId)).ReturnsAsync(false);

        // Act
        var left = await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        Assert.False(left);
    }

    [Fact]
    public async Task Execute_WhenNotInQueue_DoesNotSendNotification()
    {
        // Arrange
        _queue.Setup(q => q.RemoveAsync(_playerId)).ReturnsAsync(false);

        // Act
        await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        _queueNotifier.Verify(n => n.SendQueueUpdatedAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenInQueue_RemovesPlayerFromPresence()
    {
        // Arrange
        _queue.Setup(q => q.RemoveAsync(_playerId)).ReturnsAsync(true);

        // Act
        await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        _queuePresence.Verify(p => p.Remove(_playerId), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenNotInQueue_StillRemovesPlayerFromPresence()
    {
        // Arrange
        _queue.Setup(q => q.RemoveAsync(_playerId)).ReturnsAsync(false);

        // Act
        await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        _queuePresence.Verify(p => p.Remove(_playerId), Times.Once);
    }
}
