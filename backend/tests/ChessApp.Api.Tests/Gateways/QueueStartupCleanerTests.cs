using ChessApp.Api.Gateways;
using ChessApp.Api.Gateways.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace ChessApp.Api.Tests.Gateways;

public class QueueStartupCleanerTests
{
    private readonly Mock<IQueueGateway> _queue = new();

    // The cleaner resolves the gateway from a scope, so register the mock as a scoped service.
    private QueueStartupCleaner NewCleaner()
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => _queue.Object);
        var scopes = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        return new(scopes);
    }

    [Fact]
    public async Task StartAsync_ClearsTheQueue()
    {
        // Arrange
        var cleaner = NewCleaner();

        // Act
        await cleaner.StartAsync(CancellationToken.None);

        // Assert
        _queue.Verify(q => q.ClearAsync(), Times.Once);
    }
}
