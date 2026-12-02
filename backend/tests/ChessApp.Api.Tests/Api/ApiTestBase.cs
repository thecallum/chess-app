using System.Net.Http.Json;
using System.Threading.Channels;
using ChessApp.Api.Controllers.Responses;
using ChessApp.Api.Hubs.Responses;
using ChessApp.Api.Tests.Gateways;
using Microsoft.AspNetCore.SignalR.Client;

namespace ChessApp.Api.Tests.Api;

// Gives each API test class a running app on a clean database.
// Subclasses need [Collection(PostgresCollection.Name)] so they share the one container.
public abstract class ApiTestBase : IAsyncLifetime, IDisposable
{
    private readonly PostgresFixture _postgres;

    protected ApiTestBase(PostgresFixture postgres)
    {
        _postgres = postgres;
        Factory = new ApiFactory(postgres.ConnectionString);
    }

    protected ApiFactory Factory { get; }

    public Task InitializeAsync() => _postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => Factory.Dispose();

    // How long to wait for an event before failing, so a missing event can't hang the run.
    protected static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(5);

    // A hub connection that records every GameState it receives, in order.
    protected sealed record HubClient(HubConnection Connection, ChannelReader<GameStateResponse> States);

    protected async Task<HubClient> ConnectAsync(string cookie)
    {
        var connection = Factory.NewHubConnection(cookie);
        var states = Channel.CreateUnbounded<GameStateResponse>();
        connection.On<GameStateResponse>("GameState", state => states.Writer.TryWrite(state));
        await connection.StartAsync();
        return new HubClient(connection, states.Reader);
    }

    protected static async Task<GameStateResponse> NextStateAsync(HubClient client)
    {
        using var timeout = new CancellationTokenSource(EventTimeout);
        try
        {
            return await client.States.ReadAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException($"No GameState received within {EventTimeout.TotalSeconds}s.");
        }
    }

    protected static async Task<GameResponse> CreateGameAsync(HttpClient player)
    {
        var response = await player.PostAsJsonAsync("/api/games", new { colour = "White" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GameResponse>())!;
    }

    protected static async Task JoinGameAsync(HttpClient player, string code)
    {
        var response = await player.PostAsJsonAsync("/api/games/join", new { code });
        response.EnsureSuccessStatusCode();
    }
}
