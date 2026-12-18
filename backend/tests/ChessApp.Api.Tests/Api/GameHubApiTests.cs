using System.Net;
using ChessApp.Api.Models;
using ChessApp.Api.Tests.Gateways;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace ChessApp.Api.Tests.Api;

// Whole-stack tests of the game hub: a real SignalR client against the real app,
// auth, use cases, chess engine, EF Core and Postgres. These check the pieces are
// connected, one test per path through them. The rules themselves are unit tested.
[Collection(PostgresCollection.Name)]
public class GameHubApiTests : ApiTestBase
{
    private readonly PostgresFixture _postgres;

    public GameHubApiTests(PostgresFixture postgres) : base(postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task Connect_WithoutGuestCookie_IsRefused()
    {
        // Arrange: a hub connection with no guest cookie.
        await using var connection = Factory.NewHubConnection(cookie: null);

        // Act: try to open it.
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }

    [Fact]
    public async Task Connect_FromAnotherOrigin_IsRefused()
    {
        // Arrange: a signed-in guest whose hub connection claims to come from another site.
        var (_, cookie) = await Factory.NewPlayerWithCookieAsync();
        await using var connection = Factory.NewHubConnection(cookie, origin: "https://evil.example");

        // Act: try to open it.
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, exception.StatusCode);
    }

    [Fact]
    public async Task ConnectToGame_SendsTheCallerTheGameState()
    {
        // Arrange
        // 1. Sign in a guest, who makes a game as white.
        var (creator, creatorCookie) = await Factory.NewPlayerWithCookieAsync();
        var game = await CreateGameAsync(creator);

        // 2. Open a hub connection as that guest.
        var white = await ConnectAsync(creatorCookie);

        // Act: connect to the game.
        await white.Connection.InvokeAsync("ConnectToGame", game.GameId);

        // Assert: the reply is the game, still waiting for an opponent.
        var state = await NextStateAsync(white);
        Assert.Equal(game.GameId, state.GameId);
        Assert.Equal("waiting", state.Status);
        await white.Connection.DisposeAsync();
    }

    [Fact]
    public async Task JoinGame_SendsTheConnectedCreatorTheUpdatedGameState()
    {
        // Arrange
        // 1. Sign in two guests. Only the creator needs a hub connection.
        var (creator, creatorCookie) = await Factory.NewPlayerWithCookieAsync();
        var opponent = await Factory.NewPlayerAsync();

        // 2. The creator makes a game as white.
        var game = await CreateGameAsync(creator);

        // 3. The creator connects to the game, and gets the "waiting" state in reply.
        var white = await ConnectAsync(creatorCookie);
        await white.Connection.InvokeAsync("ConnectToGame", game.GameId);
        Assert.Equal("waiting", (await NextStateAsync(white)).Status);

        // Act: the opponent joins over REST.
        await JoinGameAsync(opponent, game.Code);

        // Assert: the creator's open connection is told.
        var onJoin = await NextStateAsync(white);
        Assert.Equal(game.GameId, onJoin.GameId);
        Assert.Equal("in_progress", onJoin.Status);
        await white.Connection.DisposeAsync();
    }

    [Fact]
    public async Task SendMove_SendsTheUpdatedGameStateToBothPlayers()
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
        var before = await NextStateAsync(white);
        await NextStateAsync(black);

        // Act: white plays the first move.
        await white.Connection.InvokeAsync("SendMove", game.GameId, 1, "{e2 - e4}");

        // Assert: both get the position after the move.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        Assert.Equal(2, whiteState.CurrentMove);
        Assert.NotEqual(before.GameState, whiteState.GameState);
        Assert.Equal(whiteState.GameState, blackState.GameState);
        Assert.Equal(2, blackState.CurrentMove);
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    [Fact]
    public async Task SendMove_WhenMoveIsCheckmate_SendsBothPlayersTheResult()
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

        // 5. Play Fool's mate up to black's last move, reading each player's update
        //    after every move.
        await white.Connection.InvokeAsync("SendMove", game.GameId, 1, "{f2 - f3}");
        await NextStateAsync(white);
        await NextStateAsync(black);
        await black.Connection.InvokeAsync("SendMove", game.GameId, 2, "{e7 - e5}");
        await NextStateAsync(white);
        await NextStateAsync(black);
        await white.Connection.InvokeAsync("SendMove", game.GameId, 3, "{g2 - g4}");
        await NextStateAsync(white);
        await NextStateAsync(black);

        // Act: the queen to h4 is checkmate.
        await black.Connection.InvokeAsync("SendMove", game.GameId, 4, "{d8 - h4}");

        // Assert
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal("completed", state.Status);
            Assert.Equal("Checkmate", state.Result);
            Assert.Equal("black", state.Winner);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    [Fact]
    public async Task SendMove_WhenPlayerHasRunOutOfTime_FailsAndSendsBothPlayersTheResult()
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

        // Act: black tries to move.
        var exception = await Assert.ThrowsAsync<HubException>(
            () => black.Connection.InvokeAsync("SendMove", game.GameId, 2, "{e7 - e5}"));

        // Assert: black's move is refused, and both are told white won on time.
        Assert.EndsWith("out_of_time", exception.Message);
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

    [Fact]
    public async Task Resign_OutOfTurn_SendsBothPlayersTheResult()
    {
        // Arrange
        // 1. Sign in two guests. The creator plays white and the opponent joins as black.
        var (creator, creatorCookie) = await Factory.NewPlayerWithCookieAsync();
        var (opponent, opponentCookie) = await Factory.NewPlayerWithCookieAsync();
        var game = await CreateGameAsync(creator);
        await JoinGameAsync(opponent, game.Code);

        // 2. Both connect to the game and read the state they're sent.
        var white = await ConnectAsync(creatorCookie);
        var black = await ConnectAsync(opponentCookie);
        await white.Connection.InvokeAsync("ConnectToGame", game.GameId);
        await black.Connection.InvokeAsync("ConnectToGame", game.GameId);
        await NextStateAsync(white);
        await NextStateAsync(black);

        // Act: it's white's turn, and black resigns anyway.
        await black.Connection.InvokeAsync("Resign", game.GameId);

        // Assert: both are told the game is over and white won.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal("completed", state.Status);
            Assert.Equal("Resignation", state.Result);
            Assert.Equal("white", state.Winner);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    [Fact]
    public async Task AbortGame_WhileWaitingForOpponent_SendsTheHostTheAbandonedResult()
    {
        // Arrange
        // 1. Sign in a guest, who makes a game as white. Nobody joins.
        var (creator, creatorCookie) = await Factory.NewPlayerWithCookieAsync();
        var game = await CreateGameAsync(creator);

        // 2. The host connects to the game and reads the state they're sent.
        var white = await ConnectAsync(creatorCookie);
        await white.Connection.InvokeAsync("ConnectToGame", game.GameId);
        await NextStateAsync(white);

        // Act
        await white.Connection.InvokeAsync("AbortGame", game.GameId);

        // Assert: the host is told the game is over, with no winner.
        var state = await NextStateAsync(white);
        Assert.Equal("completed", state.Status);
        Assert.Equal("Abandoned", state.Result);
        Assert.Null(state.Winner);
        await white.Connection.DisposeAsync();
    }

    [Fact]
    public async Task ConfirmGameEnd_WhenClockHasRunOut_SendsBothPlayersTheResult()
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

        // Act: white's clock shows black at zero, so white confirms the game has ended.
        await white.Connection.InvokeAsync("ConfirmGameEnd", game.GameId);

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

    [Fact]
    public async Task ConfirmGameEnd_WhenBothPlayersConfirmAtOnce_BothSucceedAndTheGameEndsOnce()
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

        // Act: both clocks hit zero, so both players confirm at the same time.
        var exception = await Record.ExceptionAsync(() => Task.WhenAll(
            white.Connection.InvokeAsync("ConfirmGameEnd", game.GameId),
            black.Connection.InvokeAsync("ConfirmGameEnd", game.GameId)));

        // Assert
        // 1. Neither call fails.
        Assert.Null(exception);

        // 2. Both are told white won on time.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal("completed", state.Status);
            Assert.Equal("Timeout", state.Result);
            Assert.Equal("white", state.Winner);
        }

        // 3. The stored game was completed once, with the same result.
        await using (var db = _postgres.CreateContext())
        {
            var stored = await db.Games.SingleAsync(g => g.Id == game.GameId);
            Assert.Equal(GameStatus.Completed, stored.Status);
            Assert.Equal(GameResult.Timeout, stored.Result);
            Assert.Equal(0, stored.BlackTimeRemainingMs);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    // A started game with both players connected, and the first state each was sent already read.
    private async Task<(Guid GameId, HubClient White, HubClient Black)> StartConnectedGameAsync()
    {
        var (creator, creatorCookie) = await Factory.NewPlayerWithCookieAsync();
        var (opponent, opponentCookie) = await Factory.NewPlayerWithCookieAsync();
        var game = await CreateGameAsync(creator);
        await JoinGameAsync(opponent, game.Code);

        var white = await ConnectAsync(creatorCookie);
        var black = await ConnectAsync(opponentCookie);
        await white.Connection.InvokeAsync("ConnectToGame", game.GameId);
        await black.Connection.InvokeAsync("ConnectToGame", game.GameId);
        await NextStateAsync(white);
        await NextStateAsync(black);

        return (game.GameId, white, black);
    }

    [Fact]
    public async Task OfferDraw_SendsBothPlayersTheOffer()
    {
        // Arrange
        var (gameId, white, black) = await StartConnectedGameAsync();

        // Act: white offers a draw.
        await white.Connection.InvokeAsync("OfferDraw", gameId);

        // Assert: both are told white has offered, and the game goes on.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal("in_progress", state.Status);
            Assert.Equal("white", state.DrawOffer?.OfferedBy);
            Assert.Equal("offered", state.DrawOffer?.Status);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    [Fact]
    public async Task WithdrawDraw_AfterOffering_SendsBothPlayersTheWithdrawnOffer()
    {
        // Arrange: white has offered a draw.
        var (gameId, white, black) = await StartConnectedGameAsync();
        await white.Connection.InvokeAsync("OfferDraw", gameId);
        await NextStateAsync(white);
        await NextStateAsync(black);

        // Act: white takes it back.
        await white.Connection.InvokeAsync("WithdrawDraw", gameId);

        // Assert
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal("in_progress", state.Status);
            Assert.Equal("white", state.DrawOffer?.OfferedBy);
            Assert.Equal("withdrawn", state.DrawOffer?.Status);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    [Fact]
    public async Task SendMove_WhenOffererMovesWithOfferPending_WithdrawsTheOffer()
    {
        // Arrange: white has offered a draw.
        var (gameId, white, black) = await StartConnectedGameAsync();
        await white.Connection.InvokeAsync("OfferDraw", gameId);
        await NextStateAsync(white);
        await NextStateAsync(black);

        // Act: white moves instead of waiting for an answer.
        await white.Connection.InvokeAsync("SendMove", gameId, 1, "{e2 - e4}");

        // Assert: both get the new position, with the offer withdrawn.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal(2, state.CurrentMove);
            Assert.Equal("white", state.DrawOffer?.OfferedBy);
            Assert.Equal("withdrawn", state.DrawOffer?.Status);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    [Fact]
    public async Task RejectDraw_WhenOpponentRejects_SendsBothPlayersTheRejectedOffer()
    {
        // Arrange: white has offered a draw.
        var (gameId, white, black) = await StartConnectedGameAsync();
        await white.Connection.InvokeAsync("OfferDraw", gameId);
        await NextStateAsync(white);
        await NextStateAsync(black);

        // Act: black says no.
        await black.Connection.InvokeAsync("RejectDraw", gameId);

        // Assert: the game goes on, with the offer rejected.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal("in_progress", state.Status);
            Assert.Equal("white", state.DrawOffer?.OfferedBy);
            Assert.Equal("rejected", state.DrawOffer?.Status);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    [Fact]
    public async Task SendMove_WhenOpponentMovesWithOfferPending_RejectsTheOffer()
    {
        // Arrange: white plays the first move, then offers a draw while it's black's turn.
        var (gameId, white, black) = await StartConnectedGameAsync();
        await white.Connection.InvokeAsync("SendMove", gameId, 1, "{e2 - e4}");
        await NextStateAsync(white);
        await NextStateAsync(black);
        await white.Connection.InvokeAsync("OfferDraw", gameId);
        await NextStateAsync(white);
        await NextStateAsync(black);

        // Act: black moves instead of answering.
        await black.Connection.InvokeAsync("SendMove", gameId, 2, "{e7 - e5}");

        // Assert: both get the new position, with the offer rejected.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal(3, state.CurrentMove);
            Assert.Equal("white", state.DrawOffer?.OfferedBy);
            Assert.Equal("rejected", state.DrawOffer?.Status);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }

    [Fact]
    public async Task AcceptDraw_WhenOpponentAccepts_EndsTheGameInADraw()
    {
        // Arrange: white has offered a draw.
        var (gameId, white, black) = await StartConnectedGameAsync();
        await white.Connection.InvokeAsync("OfferDraw", gameId);
        await NextStateAsync(white);
        await NextStateAsync(black);

        // Act: black accepts.
        await black.Connection.InvokeAsync("AcceptDraw", gameId);

        // Assert
        // 1. Both are told the game ended in a draw by agreement, with no winner.
        var whiteState = await NextStateAsync(white);
        var blackState = await NextStateAsync(black);
        foreach (var state in new[] { whiteState, blackState })
        {
            Assert.Equal("completed", state.Status);
            Assert.Equal("DrawByAgreement", state.Result);
            Assert.Null(state.Winner);
            Assert.Null(state.DrawOffer);
        }

        // 2. The stored game and offer agree.
        await using (var db = _postgres.CreateContext())
        {
            var stored = await db.Games.SingleAsync(g => g.Id == gameId);
            Assert.Equal(GameStatus.Completed, stored.Status);
            Assert.Equal(GameResult.DrawByAgreement, stored.Result);
            var offer = await db.DrawOffers.SingleAsync(o => o.GameId == gameId);
            Assert.Equal(DrawOfferStatus.Accepted, offer.Status);
        }
        await white.Connection.DisposeAsync();
        await black.Connection.DisposeAsync();
    }
}
