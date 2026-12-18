using ChessApp.Api.Models;
using ChessApp.Api.Scheduler;
using ChessApp.Api.Tests.Gateways;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ChessApp.Api.Tests.Api;

// A basic wiring check: the real job, use cases and Postgres, with one timed out game and
// one abandoned game. The scheduler is off in tests, so the job is run by hand.
[Collection(PostgresCollection.Name)]
public class GameCleanupJobApiTests : ApiTestBase
{
    private readonly PostgresFixture _postgres;

    public GameCleanupJobApiTests(PostgresFixture postgres) : base(postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task Invoke_EndsTheTimedOutGameAndTheAbandonedGame()
    {
        // Arrange
        // 1. A game both players joined, with white's first move made an hour ago,
        //    so black's ten minutes have run out.
        var white = await Factory.NewPlayerAsync();
        var black = await Factory.NewPlayerAsync();
        var timedOut = await CreateGameAsync(white);
        await JoinGameAsync(black, timedOut.Code);

        // 2. A game nobody joined, created two days ago.
        var abandoned = await CreateGameAsync(await Factory.NewPlayerAsync());

        await using (var db = _postgres.CreateContext())
        {
            await db.Games
                .Where(g => g.Id == timedOut.GameId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(g => g.Status, GameStatus.InProgress)
                    .SetProperty(g => g.CurrentMove, 2)
                    .SetProperty(g => g.LastMoveAt, DateTime.UtcNow.AddHours(-1)));

            // CreatedAt can't be set through the model, so it's set with SQL.
            var twoDaysAgo = DateTime.UtcNow.AddDays(-2);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE "Games" SET "CreatedAt" = {twoDaysAgo} WHERE "Id" = {abandoned.GameId}""");
        }

        // Act: run the job, as the scheduler would.
        using (var scope = Factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<GameCleanupJob>().Invoke();
        }

        // Assert
        await using (var db = _postgres.CreateContext())
        {
            var timedOutGame = await db.Games.SingleAsync(g => g.Id == timedOut.GameId);
            Assert.Equal(GameStatus.Completed, timedOutGame.Status);
            Assert.Equal(GameResult.Timeout, timedOutGame.Result);

            var abandonedGame = await db.Games.SingleAsync(g => g.Id == abandoned.GameId);
            Assert.Equal(GameStatus.Completed, abandonedGame.Status);
            Assert.Equal(GameResult.Abandoned, abandonedGame.Result);
        }
    }
}
