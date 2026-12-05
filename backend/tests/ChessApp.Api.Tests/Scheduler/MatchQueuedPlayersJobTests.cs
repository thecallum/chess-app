using ChessApp.Api.Scheduler;
using ChessApp.Api.UseCases.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ChessApp.Api.Tests.Scheduler;

public class MatchQueuedPlayersJobTests
{
    private readonly Mock<IMatchQueuedPlayersUseCase> _useCase = new();

    private MatchQueuedPlayersJob NewJob() =>
        new(NullLogger<MatchQueuedPlayersJob>.Instance, _useCase.Object);

    [Fact]
    public async Task Invoke_RunsTheMatchingUseCase()
    {
        // Arrange
        _useCase.Setup(u => u.ExecuteAsync()).ReturnsAsync(2);

        // Act
        await NewJob().Invoke();

        // Assert
        _useCase.Verify(u => u.ExecuteAsync(), Times.Once);
    }
}
