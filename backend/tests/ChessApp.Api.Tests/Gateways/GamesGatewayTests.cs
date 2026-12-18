using ChessApp.Api.Gateways;
using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using Moq;

namespace ChessApp.Api.Tests.Gateways;

[Collection(PostgresCollection.Name)]
public class GamesGatewayTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;

    public GamesGatewayTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    public Task InitializeAsync() => _postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // Each call gets its own context, like separate requests would.
    private GamesGateway NewGateway() => new(_postgres.CreateContext(), TimeProvider.System);

    private static Game NewGame(PieceColour ownerColour = PieceColour.White, string? code = null) =>
        new(Guid.NewGuid(), ownerColour, code ?? Guid.NewGuid().ToString("N"));

    // CreateGameAsync

    [Fact]
    public async Task CreateGame_WhenCodeAlreadyUsed_ReturnsFalse()
    {
        // Arrange
        var first = NewGame(code: "SAME");
        var second = NewGame(code: "SAME");
        await NewGateway().CreateGameAsync(first);

        // Act
        var created = await NewGateway().CreateGameAsync(second);

        // Assert
        Assert.False(created);
        Assert.Null(await NewGateway().GetGameByIdAsync(second.Id));
        Assert.NotNull(await NewGateway().GetGameByIdAsync(first.Id));
    }

    [Fact]
    public async Task CreateGame_WhenValid_CreatesGame()
    {
        // Arrange
        var game = NewGame(PieceColour.Black, "ABC123");

        // Act
        var created = await NewGateway().CreateGameAsync(game);

        // Assert
        Assert.True(created);
        var saved = await NewGateway().GetGameByIdAsync(game.Id);
        Assert.NotNull(saved);
        Assert.Equal("ABC123", saved.GameInviteCode);
        Assert.Equal(game.BlackClientId, saved.BlackClientId);
        Assert.Null(saved.WhiteClientId);
        Assert.Equal(GameStatus.WaitingForOpponent, saved.Status);
    }

    // GetGameByIdAsync

    [Fact]
    public async Task GetGameByIdAsync_WhenNotFound_ReturnsNull()
    {
        // Arrange
        var unknownId = Guid.NewGuid();

        // Act
        var game = await NewGateway().GetGameByIdAsync(unknownId);

        // Assert
        Assert.Null(game);
    }

    [Fact]
    public async Task GetGameByIdAsync_WhenFound_ReturnsGame()
    {
        // Arrange
        var game = NewGame();
        await NewGateway().CreateGameAsync(game);

        // Act
        var found = await NewGateway().GetGameByIdAsync(game.Id);

        // Assert
        Assert.NotNull(found);
        Assert.Equal(game.Id, found.Id);
        Assert.Equal(game.GameInviteCode, found.GameInviteCode);
    }

    [Fact]
    public async Task GetGameByIdAsync_WhenGameHasManyDrawOffers_IncludesTheLatest()
    {
        // Arrange: the first offer is closed so a second can be made.
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var game = NewGame();
        game.BlackClientId = Guid.NewGuid();
        game.Status = GameStatus.InProgress;
        await NewGateway().CreateGameAsync(game);
        var offers = new DrawOffersGateway(_postgres.CreateContext());
        var first = new DrawOffer(game.Id, game.WhiteClientId!.Value, now);
        await offers.CreateAsync(first);
        await offers.ResolveAsync(first.Id, DrawOfferStatus.Rejected, now.AddSeconds(1));
        var second = new DrawOffer(game.Id, game.BlackClientId.Value, now.AddMinutes(1));
        await offers.CreateAsync(second);

        // Act
        var found = await NewGateway().GetGameByIdAsync(game.Id);

        // Assert
        Assert.NotNull(found!.LatestDrawOffer);
        Assert.Equal(second.Id, found.LatestDrawOffer.Id);
        Assert.Equal(DrawOfferStatus.Pending, found.LatestDrawOffer.Status);
    }

    [Fact]
    public async Task GetGameByIdAsync_WhenGameHasNoDrawOffers_LatestDrawOfferIsNull()
    {
        // Arrange
        var game = NewGame();
        await NewGateway().CreateGameAsync(game);

        // Act
        var found = await NewGateway().GetGameByIdAsync(game.Id);

        // Assert
        Assert.Null(found!.LatestDrawOffer);
    }

    // JoinGameByCodeAsync

    [Fact]
    public async Task JoinGame_WhenGameNotFound_ReturnsInvalidCodeResponse()
    {
        // Arrange
        var playerId = Guid.NewGuid();

        // Act
        var result = await NewGateway().JoinGameByCodeAsync("NOSUCHCODE", playerId);

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(JoinGameByCodeError.InvalidCode, result.Error);
    }

    [Fact]
    public async Task JoinGame_WhenAlreadyInTheGame_ReturnsTheGame()
    {
        // Arrange
        var game = NewGame(PieceColour.White, "MINE");
        await NewGateway().CreateGameAsync(game);

        // Act
        var result = await NewGateway().JoinGameByCodeAsync("MINE", game.WhiteClientId!.Value);

        // Assert
        Assert.Null(result.Error);
        Assert.Equal(game.Id, result.Game?.Id);
        Assert.Null(result.Game?.BlackClientId);
    }

    [Fact]
    public async Task JoinGame_WhenInviteClosed_ReturnsNotJoinableError()
    {
        // Arrange
        var game = NewGame(PieceColour.White, "CLOSED");
        game.Status = GameStatus.InProgress;
        await NewGateway().CreateGameAsync(game);

        // Act
        var result = await NewGateway().JoinGameByCodeAsync("CLOSED", Guid.NewGuid());

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(JoinGameByCodeError.NotJoinable, result.Error);
    }

    [Fact]
    public async Task JoinGame_WhenBothPlayersSet_ReturnsGameFullError()
    {
        // Arrange
        // Shouldn't happen while the status is still WaitingForOpponent, but the check exists.
        var game = NewGame(PieceColour.White, "FULL");
        game.BlackClientId = Guid.NewGuid();
        await NewGateway().CreateGameAsync(game);

        // Act
        var result = await NewGateway().JoinGameByCodeAsync("FULL", Guid.NewGuid());

        // Assert
        Assert.Null(result.Game);
        Assert.Equal(JoinGameByCodeError.GameFull, result.Error);
    }

    [Fact]
    public async Task JoinGame_JoinsGameAsWhitePlayer()
    {
        // Arrange
        var game = NewGame(PieceColour.Black, "JOINWHITE");
        await NewGateway().CreateGameAsync(game);
        var joinerId = Guid.NewGuid();

        // Act
        var result = await NewGateway().JoinGameByCodeAsync("JOINWHITE", joinerId);

        // Assert
        Assert.Null(result.Error);
        Assert.Equal(joinerId, result.Game?.WhiteClientId);
        Assert.Equal(game.BlackClientId, result.Game?.BlackClientId);
        Assert.Equal(GameStatus.WaitingForFirstMove, result.Game?.Status);

        var saved = await NewGateway().GetGameByIdAsync(game.Id);
        Assert.Equal(joinerId, saved?.WhiteClientId);
        Assert.Equal(GameStatus.WaitingForFirstMove, saved?.Status);
    }

    [Fact]
    public async Task JoinGame_JoinsGameAsBlackPlayer()
    {
        // Arrange
        var game = NewGame(PieceColour.White, "JOINBLACK");
        await NewGateway().CreateGameAsync(game);
        var joinerId = Guid.NewGuid();

        // Act
        var result = await NewGateway().JoinGameByCodeAsync("JOINBLACK", joinerId);

        // Assert
        Assert.Null(result.Error);
        Assert.Equal(joinerId, result.Game?.BlackClientId);
        Assert.Equal(game.WhiteClientId, result.Game?.WhiteClientId);
        Assert.Equal(GameStatus.WaitingForFirstMove, result.Game?.Status);

        var saved = await NewGateway().GetGameByIdAsync(game.Id);
        Assert.Equal(joinerId, saved?.BlackClientId);
        Assert.Equal(GameStatus.WaitingForFirstMove, saved?.Status);
    }

    // Concurrency.
    // We can't pause the gateway between its read and its update, so this can't force the exact
    // race. Instead it fires many joins at once, each on its own connection. If the seat update
    // weren't atomic, more than one of them would win it.
    [Fact]
    public async Task JoinGame_WhenManyJoinAtOnce_SeatsExactlyOnePlayer()
    {
        // Arrange
        var game = NewGame(PieceColour.White, "RACE");
        await NewGateway().CreateGameAsync(game);
        var joinerIds = Enumerable.Range(0, 8).Select(_ => Guid.NewGuid()).ToList();

        // Act
        var results = await Task.WhenAll(joinerIds.Select(id =>
            Task.Run(() => NewGateway().JoinGameByCodeAsync("RACE", id))));

        // Assert
        var winners = results.Where(r => r.Error is null).ToList();
        var losers = results.Where(r => r.Error is not null).ToList();
        Assert.Single(winners);
        Assert.All(losers, r => Assert.True(
            r.Error is JoinGameByCodeError.GameFull or JoinGameByCodeError.NotJoinable));

        var saved = await NewGateway().GetGameByIdAsync(game.Id);
        Assert.Contains(saved!.BlackClientId, joinerIds.Select(id => (Guid?)id));
        Assert.Equal(saved.BlackClientId, winners.Single().Game?.BlackClientId);
    }

    [Fact]
    public async Task SaveMoveAsync_SavesChangesToGame()
    {
        // Arrange: a seated game, then a first move that ends it, all in memory.
        var start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var game = NewGame(code: "SAVE01");
        game.BlackClientId = Guid.NewGuid();
        game.Status = GameStatus.WaitingForFirstMove;
        await NewGateway().CreateGameAsync(game);
        var loaded = (await NewGateway().GetGameByIdAsync(game.Id))!;
        loaded.Start(start);
        loaded.RecordMove("{e2 - e4}", "position-after", PieceColour.White, 590_000, start);
        loaded.Complete(GameResult.Checkmate, PieceColour.White, start);

        // Act
        var saved = await NewGateway().SaveMoveAsync(loaded, expectedMove: 1);

        // Assert
        Assert.True(saved);
        var stored = (await NewGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal("position-after", stored.GameState);
        Assert.Equal(["{e2 - e4}"], stored.Moves);
        Assert.Equal(2, stored.CurrentMove);
        Assert.Equal(590_000, stored.WhiteTimeRemainingMs);
        Assert.Equal(start, stored.LastMoveAt);
        Assert.Equal(start, stored.StartedAt);
        Assert.Equal(GameStatus.Completed, stored.Status);
        Assert.Equal(GameResult.Checkmate, stored.Result);
        Assert.Equal(game.WhiteClientId, stored.WinningPlayerId);
        Assert.Equal(start, stored.CompletedAt);
        // Seats and invite code aren't SaveMoveAsync's to change.
        Assert.Equal(game.WhiteClientId, stored.WhiteClientId);
        Assert.Equal(game.BlackClientId, stored.BlackClientId);
        Assert.Equal("SAVE01", stored.GameInviteCode);
    }

    [Fact]
    public async Task SaveMoveAsync_WhenGameCompleted_DoesntSave()
    {
        // Arrange
        var game = NewGame();
        game.Status = GameStatus.Completed;
        game.GameState = "final-position";
        await NewGateway().CreateGameAsync(game);
        var loaded = (await NewGateway().GetGameByIdAsync(game.Id))!;
        loaded.GameState = "changed";

        // Act
        var saved = await NewGateway().SaveMoveAsync(loaded, expectedMove: 1);

        // Assert
        Assert.False(saved);
        var stored = (await NewGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal("final-position", stored.GameState);
    }

    [Fact]
    public async Task SaveMoveAsync_WhenExpectedMoveDoesntMatch_DoesntSave()
    {
        // Arrange: the stored game is on move 1.
        var game = NewGame();
        game.Status = GameStatus.InProgress;
        game.GameState = "original-position";
        await NewGateway().CreateGameAsync(game);
        var loaded = (await NewGateway().GetGameByIdAsync(game.Id))!;
        loaded.GameState = "changed";

        // Act: saved as if it had been read on move 2.
        var saved = await NewGateway().SaveMoveAsync(loaded, expectedMove: 2);

        // Assert
        Assert.False(saved);
        var stored = (await NewGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal("original-position", stored.GameState);
    }

    // GetTimedOutGameIdsAsync

    private static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Offset = TimeSpan.FromSeconds(10);

    // A gateway whose clock is fixed at Now.
    private GamesGateway NewGatewayAtNow()
    {
        var timeProvider = new Mock<TimeProvider>();
        timeProvider.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(Now));
        return new(_postgres.CreateContext(), timeProvider.Object);
    }

    // A stored game on the given move, last moved at the given time, with both clocks
    // set to the time left. White is to move on odd moves and black on even ones.
    private async Task<Game> CreateGameWithClockAsync(
        GameStatus status, int currentMove, DateTime? lastMoveAt, int timeLeftMs)
    {
        var game = NewGame();
        game.BlackClientId = Guid.NewGuid();
        game.Status = status;
        game.CurrentMove = currentMove;
        game.LastMoveAt = lastMoveAt;
        game.WhiteTimeRemainingMs = timeLeftMs;
        game.BlackTimeRemainingMs = timeLeftMs;
        await NewGateway().CreateGameAsync(game);
        return game;
    }

    [Fact]
    public async Task GetTimedOutGameIds_WhenNoGamesHaveTimedOut_ReturnsEmptyList()
    {
        // Arrange: a game with a minute still on the clock.
        await CreateGameWithClockAsync(GameStatus.InProgress, 2, Now, 60_000);

        // Act
        var ids = await NewGatewayAtNow().GetTimedOutGameIdsAsync(Offset);

        // Assert
        Assert.Empty(ids);
    }

    [Fact]
    public async Task GetTimedOutGameIds_WhenTimeHasRunOut_ReturnsTheGame()
    {
        // Arrange: a minute left at the last move, two minutes ago.
        var game = await CreateGameWithClockAsync(GameStatus.InProgress, 2, Now.AddMinutes(-2), 60_000);

        // Act
        var ids = await NewGatewayAtNow().GetTimedOutGameIdsAsync(Offset);

        // Assert
        Assert.Equal([game.Id], ids);
    }

    [Fact]
    public async Task GetTimedOutGameIds_ReturnsOnlyGamesInProgress()
    {
        // Arrange: three games whose clocks have run out, only one of them in progress.
        var inProgress = await CreateGameWithClockAsync(GameStatus.InProgress, 2, Now.AddMinutes(-2), 60_000);
        await CreateGameWithClockAsync(GameStatus.WaitingForOpponent, 2, Now.AddMinutes(-2), 60_000);
        await CreateGameWithClockAsync(GameStatus.Completed, 2, Now.AddMinutes(-2), 60_000);

        // Act
        var ids = await NewGatewayAtNow().GetTimedOutGameIdsAsync(Offset);

        // Assert
        Assert.Equal([inProgress.Id], ids);
    }


    // CompleteGameAsync

    [Fact]
    public async Task CompleteGameAsync_SavesTheResult_AndKeepsAMoveSavedSinceTheRead()
    {
        // Arrange: a game read for resigning, then the opponent's move is saved before the resign.
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var game = NewGame();
        game.BlackClientId = Guid.NewGuid();
        game.Status = GameStatus.InProgress;
        game.GameState = "original-position";
        await NewGateway().CreateGameAsync(game);
        var resigning = (await NewGateway().GetGameByIdAsync(game.Id))!;
        var moving = (await NewGateway().GetGameByIdAsync(game.Id))!;
        moving.RecordMove("{e2 - e4}", "position-after", PieceColour.White, 590_000, now);
        await NewGateway().SaveMoveAsync(moving, expectedMove: 1);
        resigning.Resign(PieceColour.White, now);

        // Act
        var completed = await NewGateway().CompleteGameAsync(resigning);

        // Assert: the result is saved, and the move is still there.
        Assert.True(completed);
        var stored = (await NewGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal(GameStatus.Completed, stored.Status);
        Assert.Equal(GameResult.Resignation, stored.Result);
        Assert.Equal(game.BlackClientId, stored.WinningPlayerId);
        Assert.Equal(now, stored.CompletedAt);
        Assert.Equal("position-after", stored.GameState);
        Assert.Equal(["{e2 - e4}"], stored.Moves);
        Assert.Equal(2, stored.CurrentMove);
        Assert.Equal(590_000, stored.WhiteTimeRemainingMs);
    }

    [Fact]
    public async Task CompleteGameAsync_WhenGameAlreadyCompleted_DoesntSave()
    {
        // Arrange: the stored game already ended in checkmate.
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var game = NewGame();
        game.BlackClientId = Guid.NewGuid();
        game.Status = GameStatus.InProgress;
        await NewGateway().CreateGameAsync(game);
        var resigning = (await NewGateway().GetGameByIdAsync(game.Id))!;
        var checkmated = (await NewGateway().GetGameByIdAsync(game.Id))!;
        checkmated.Complete(GameResult.Checkmate, PieceColour.White, now);
        await NewGateway().CompleteGameAsync(checkmated);
        resigning.Resign(PieceColour.White, now.AddSeconds(1));

        // Act
        var completed = await NewGateway().CompleteGameAsync(resigning);

        // Assert: the first result stands.
        Assert.False(completed);
        var stored = (await NewGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal(GameResult.Checkmate, stored.Result);
        Assert.Equal(game.WhiteClientId, stored.WinningPlayerId);
        Assert.Equal(now, stored.CompletedAt);
    }

    // GetStaleGameIdsAsync

    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    // A gateway whose clock is the given number of hours after now. CreatedAt is set when
    // the game is made, so a game made now is that many hours old to this gateway.
    private GamesGateway NewGatewayHoursLater(int hours)
    {
        var timeProvider = new Mock<TimeProvider>();
        timeProvider.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(DateTime.UtcNow.AddHours(hours)));
        return new(_postgres.CreateContext(), timeProvider.Object);
    }

    private async Task<Game> CreateGameWithStatusAsync(GameStatus status, DateTime? completedAt = null)
    {
        var game = NewGame();
        game.Status = status;
        game.CompletedAt = completedAt;
        await NewGateway().CreateGameAsync(game);
        return game;
    }

    [Fact]
    public async Task GetStaleGameIds_WhenNoGamesFound_ReturnsEmptyList()
    {
        // Arrange: no games stored.

        // Act
        var ids = await NewGatewayHoursLater(25).GetStaleGameIdsAsync(MaxAge);

        // Assert
        Assert.Empty(ids);
    }

    [Fact]
    public async Task GetStaleGameIds_ReturnsOnlyGamesWaitingToStart()
    {
        // Arrange: four old games, two of them waiting to start.
        var waitingForOpponent = await CreateGameWithStatusAsync(GameStatus.WaitingForOpponent);
        var waitingForFirstMove = await CreateGameWithStatusAsync(GameStatus.WaitingForFirstMove);
        await CreateGameWithStatusAsync(GameStatus.InProgress);
        await CreateGameWithStatusAsync(GameStatus.Completed);

        // Act
        var ids = await NewGatewayHoursLater(25).GetStaleGameIdsAsync(MaxAge);

        // Assert
        Assert.Equal(2, ids.Count);
        Assert.Contains(waitingForOpponent.Id, ids);
        Assert.Contains(waitingForFirstMove.Id, ids);
    }

    [Fact]
    public async Task GetStaleGameIds_DoesNotReturnCompletedGames()
    {
        // Arrange: an old game that is still waiting, and one with a completion time.
        var waiting = await CreateGameWithStatusAsync(GameStatus.WaitingForOpponent);
        await CreateGameWithStatusAsync(GameStatus.WaitingForOpponent, completedAt: DateTime.UtcNow);

        // Act
        var ids = await NewGatewayHoursLater(25).GetStaleGameIdsAsync(MaxAge);

        // Assert
        Assert.Equal([waiting.Id], ids);
    }

    [Fact]
    public async Task GetStaleGameIds_DoesNotReturnGamesCreatedAfterTheCutoff()
    {
        // Arrange: a game that is 23 hours old to the gateway, inside the 24 hour limit.
        await CreateGameWithStatusAsync(GameStatus.WaitingForOpponent);

        // Act
        var ids = await NewGatewayHoursLater(23).GetStaleGameIdsAsync(MaxAge);

        // Assert
        Assert.Empty(ids);
    }

    // AbandonGameAsync

    [Theory]
    [InlineData(GameStatus.WaitingForOpponent)]
    [InlineData(GameStatus.WaitingForFirstMove)]
    public async Task AbandonGameAsync_WhenGameIsWaiting_SavesTheResult(GameStatus status)
    {
        // Arrange
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var game = await CreateGameWithStatusAsync(status);
        var abandoning = (await NewGateway().GetGameByIdAsync(game.Id))!;
        abandoning.Abandon(now);

        // Act
        var abandoned = await NewGateway().AbandonGameAsync(abandoning);

        // Assert
        Assert.True(abandoned);
        var stored = (await NewGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal(GameStatus.Completed, stored.Status);
        Assert.Equal(GameResult.Abandoned, stored.Result);
        Assert.Null(stored.WinningPlayerId);
        Assert.Equal(now, stored.CompletedAt);
    }

    [Fact]
    public async Task AbandonGameAsync_WhenGameNotFound_ReturnsFalse()
    {
        // Arrange: a game that was never stored.
        var unknown = NewGame();
        unknown.Abandon(DateTime.UtcNow);

        // Act
        var abandoned = await NewGateway().AbandonGameAsync(unknown);

        // Assert
        Assert.False(abandoned);
    }

    [Theory]
    [InlineData(GameStatus.InProgress)]
    [InlineData(GameStatus.Completed)]
    public async Task AbandonGameAsync_WhenGameIsNoLongerWaiting_DoesntSave(GameStatus status)
    {
        // Arrange: the stored game has moved on since it was read as waiting.
        var game = await CreateGameWithStatusAsync(status);
        var abandoning = (await NewGateway().GetGameByIdAsync(game.Id))!;
        abandoning.Abandon(DateTime.UtcNow);

        // Act
        var abandoned = await NewGateway().AbandonGameAsync(abandoning);

        // Assert
        Assert.False(abandoned);
        var stored = (await NewGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal(status, stored.Status);
        Assert.Null(stored.Result);
    }

    // HasActiveGameAsync

    private async Task<Game> CreateGameForPlayerAsync(Guid playerId, GameStatus status, DateTime? completedAt = null)
    {
        var game = new Game(playerId, PieceColour.White, Guid.NewGuid().ToString("N"))
        {
            Status = status,
            CompletedAt = completedAt,
        };
        await NewGateway().CreateGameAsync(game);
        return game;
    }

    [Fact]
    public async Task HasActiveGame_WhenPlayerIsInNoGame_ReturnsFalse()
    {
        // Arrange: a game that belongs to someone else.
        await CreateGameForPlayerAsync(Guid.NewGuid(), GameStatus.InProgress);

        // Act
        var hasActiveGame = await NewGateway().HasActiveGameAsync(Guid.NewGuid());

        // Assert
        Assert.False(hasActiveGame);
    }

    [Fact]
    public async Task HasActiveGame_WhenPlayerIsInAnInProgressGame_ReturnsTrue()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        await CreateGameForPlayerAsync(playerId, GameStatus.InProgress);

        // Act
        var hasActiveGame = await NewGateway().HasActiveGameAsync(playerId);

        // Assert
        Assert.True(hasActiveGame);
    }

    [Fact]
    public async Task HasActiveGame_WhenPlayerIsInACompletedGame_ReturnsFalse()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        await CreateGameForPlayerAsync(playerId, GameStatus.Completed, completedAt: DateTime.UtcNow);

        // Act
        var hasActiveGame = await NewGateway().HasActiveGameAsync(playerId);

        // Assert
        Assert.False(hasActiveGame);
    }

    // GetGamesForPlayerAsync

    [Fact]
    public async Task GetGamesForPlayer_ReturnsTheActiveGamesAssignedToThePlayer()
    {
        // Arrange: one game with the player as white, one as black, and a game that is someone else's.
        var playerId = Guid.NewGuid();
        var asWhite = await CreateGameForPlayerAsync(playerId, GameStatus.InProgress);
        var asBlack = new Game(Guid.NewGuid(), PieceColour.White, Guid.NewGuid().ToString("N"))
        {
            BlackClientId = playerId,
            Status = GameStatus.WaitingForFirstMove,
        };
        await NewGateway().CreateGameAsync(asBlack);
        await CreateGameForPlayerAsync(Guid.NewGuid(), GameStatus.InProgress);

        // Act
        var games = await NewGateway().GetGamesForPlayerAsync(playerId, 20);

        // Assert
        Assert.Equal(
            new[] { asWhite.Id, asBlack.Id }.Order(),
            games.Select(g => g.Id).Order());
    }

    [Fact]
    public async Task GetGamesForPlayer_WhenPlayerHasNoGames_ReturnsEmptyList()
    {
        // Arrange: a game that belongs to someone else.
        await CreateGameForPlayerAsync(Guid.NewGuid(), GameStatus.InProgress);

        // Act
        var games = await NewGateway().GetGamesForPlayerAsync(Guid.NewGuid(), 20);

        // Assert
        Assert.Empty(games);
    }

    [Fact]
    public async Task GetGamesForPlayer_DoesNotReturnCompletedGames()
    {
        // Arrange: one game still going, and one that has finished.
        var playerId = Guid.NewGuid();
        var active = await CreateGameForPlayerAsync(playerId, GameStatus.InProgress);
        await CreateGameForPlayerAsync(playerId, GameStatus.Completed, completedAt: DateTime.UtcNow);

        // Act
        var games = await NewGateway().GetGamesForPlayerAsync(playerId, 20);

        // Assert
        Assert.Equal([active.Id], games.Select(g => g.Id));
    }
}
