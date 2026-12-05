using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

public class GetQueueSizeUseCaseTests
{
    private readonly Mock<IQueueGateway> _queue = new();

    private GetQueueSizeUseCase NewUseCase() => new(_queue.Object);

    [Fact]
    public async Task Execute_ReturnsTheNumberOfPlayersInTheQueue()
    {
        // Arrange
        var count = Random.Shared.Next(1, 100);
        _queue.Setup(q => q.CountAsync()).ReturnsAsync(count);

        // Act
        var size = await NewUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(count, size);
    }
}
