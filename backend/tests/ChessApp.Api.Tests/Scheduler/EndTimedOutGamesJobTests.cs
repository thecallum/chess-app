using ChessApp.Api.Scheduler;
using ChessApp.Api.Tests.Api;
using ChessApp.Api.Tests.Gateways;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ChessApp.Api.Tests.Scheduler;

// Whole-stack test of the timeout job: the real job, use case, Postgres and hub, with
// players connected over SignalR. The scheduler is off in tests, so the job is run by hand.
[Collection(PostgresCollection.Name)]
public class EndTimedOutGamesJobTests : ApiTestBase
{
    private readonly PostgresFixture _postgres;

    public EndTimedOutGamesJobTests(PostgresFixture postgres) : base(postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task Invoke_WhenPlayerHasRunOutOfTime_SendsBothPlayersTheResult()
    {
        // Arrange
        // 1. Sign in two guests.
        var (creator, creatorCookie) = await Factory.NewPlayerWithCookieAsync();
        var (opponent, opponentCookie) = await Factory.NewPlayerWithCookieAsync();

        // 2. The creator makes a game as white, and the opponent joins it over REST.
        var game = await CreateGameAsync(creator);
        await JoinGameAsync(opponent, game.Code);

        // 3. Both open a hub connection and connect to the game.
        var white = await ConnectAsync(creatorCookie);
        var black = await ConnectAsync(opponentCookie);
        await white.Connection.InvokeAsync("ConnectToGame", game.GameId);
        await black.Connection.InvokeAsync("ConnectToGame", game.GameId);

        // 4. Each receives the current state in reply. Read it so the next one is fresh.
        await NextStateAsync(white);
        await NextStateAsync(black);

        // 5. White plays the first move, which starts black's clock.
        await white.Connection.InvokeAsync("SendMove", game.GameId, 1, "{e2 - e4}");
        await NextStateAsync(white);
        await NextStateAsync(black);

        // 6. Pretend black has been thinking for an hour, far longer than their ten
        //    minutes, by moving the last move's time back in the database.
        await using (var db = _postgres.CreateContext())
        {
            await db.Games
                .Where(g => g.Id == game.GameId)
                .ExecuteUpdateAsync(s => s.SetProperty(g => g.LastMoveAt, DateTime.UtcNow.AddHours(-1)));
        }

        // Act: run the job, as the scheduler would.
        using (var scope = Factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<EndTimedOutGamesJob>().Invoke();
        }

        // Assert: both are told white won on time.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal("completed", state.Status);
            Assert.Equal("Timeout", state.Result);
            Assert.Equal("white", state.Winner);
            Assert.Equal(0, state.BlackTimeRemainingMs);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }
}
