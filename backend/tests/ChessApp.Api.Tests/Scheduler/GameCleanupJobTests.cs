using ChessApp.Api.Scheduler;
using ChessApp.Api.UseCases.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ChessApp.Api.Tests.Scheduler;

// The use cases are mocked. These tests only check the job calls each one and
// carries on when one throws.
public class GameCleanupJobTests
{
    private readonly Mock<IEndTimedOutGamesUseCase> _endTimedOutGames = new();
    private readonly Mock<IEndStaleGamesUseCase> _endStaleGames = new();

    private GameCleanupJob NewJob() =>
        new(NullLogger<GameCleanupJob>.Instance, _endTimedOutGames.Object, _endStaleGames.Object);

    [Fact]
    public async Task Invoke_EndsTimedOutGames()
    {
        // Arrange
        _endTimedOutGames.Setup(u => u.ExecuteAsync()).ReturnsAsync(2);

        // Act
        var exception = await Record.ExceptionAsync(() => NewJob().Invoke());

        // Assert
        Assert.Null(exception);
        _endTimedOutGames.Verify(u => u.ExecuteAsync(), Times.Once);
    }

    [Fact]
    public async Task Invoke_WhenEndingTimedOutGamesFails_CatchesTheException()
    {
        // Arrange
        _endTimedOutGames.Setup(u => u.ExecuteAsync()).ThrowsAsync(new InvalidOperationException());

        // Act
        var exception = await Record.ExceptionAsync(() => NewJob().Invoke());

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task Invoke_EndsStaleGames()
    {
        // Arrange
        _endStaleGames.Setup(u => u.ExecuteAsync()).ReturnsAsync(2);

        // Act
        var exception = await Record.ExceptionAsync(() => NewJob().Invoke());

        // Assert
        Assert.Null(exception);
        _endStaleGames.Verify(u => u.ExecuteAsync(), Times.Once);
    }

    [Fact]
    public async Task Invoke_WhenEndingStaleGamesFails_CatchesTheException()
    {
        // Arrange
        _endStaleGames.Setup(u => u.ExecuteAsync()).ThrowsAsync(new InvalidOperationException());

        // Act
        var exception = await Record.ExceptionAsync(() => NewJob().Invoke());

        // Assert
        Assert.Null(exception);
    }
}
