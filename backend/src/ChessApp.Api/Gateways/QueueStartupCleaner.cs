using ChessApp.Api.Gateways.Interfaces;

namespace ChessApp.Api.Gateways;

// Empties the queue when the app starts. Every hub connection drops on a restart, so any row
// left over has no one behind it. Register it after the DatabaseMigrator so the table exists.
public sealed class QueueStartupCleaner : IHostedService
{
    private readonly IServiceScopeFactory _scopes;

    public QueueStartupCleaner(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopes.CreateScope();
        var queue = scope.ServiceProvider.GetRequiredService<IQueueGateway>();
        await queue.ClearAsync();
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
