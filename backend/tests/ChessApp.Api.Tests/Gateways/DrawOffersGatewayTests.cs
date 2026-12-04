using ChessApp.Api.Gateways;
using ChessApp.Api.Models;

namespace ChessApp.Api.Tests.Gateways;

[Collection(PostgresCollection.Name)]
public class DrawOffersGatewayTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;

    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public DrawOffersGatewayTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    public Task InitializeAsync() => _postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // Each call gets its own context, like separate requests would.
    private DrawOffersGateway NewGateway() => new(_postgres.CreateContext());

    private GamesGateway NewGamesGateway() => new(_postgres.CreateContext(), TimeProvider.System);

    // A stored game in progress with both players seated. Offers need a game to belong to.
    private async Task<Game> SeedGameAsync()
    {
        var game = new Game(Guid.NewGuid(), PieceColour.White, Guid.NewGuid().ToString("N"))
        {
            BlackClientId = Guid.NewGuid(),
            Status = GameStatus.InProgress,
        };
        await NewGamesGateway().CreateGameAsync(game);
        return game;
    }

    private async Task<DrawOffer> SeedOfferAsync(Game game, DateTime createdAt)
    {
        var offer = new DrawOffer(game.Id, game.WhiteClientId!.Value, createdAt);
        await NewGateway().CreateAsync(offer);
        return offer;
    }

    // CreateAsync

    [Fact]
    public async Task CreateAsync_WhenValid_SavesOffer()
    {
        // Arrange
        var game = await SeedGameAsync();
        var offer = new DrawOffer(game.Id, game.WhiteClientId!.Value, _now);

        // Act
        var created = await NewGateway().CreateAsync(offer);

        // Assert
        Assert.True(created);
        var stored = await NewGateway().GetLatestAsync(game.Id);
        Assert.NotNull(stored);
        Assert.Equal(offer.Id, stored.Id);
        Assert.Equal(game.WhiteClientId, stored.OfferedById);
        Assert.Equal(_now, stored.CreatedAt);
        Assert.Equal(DrawOfferStatus.Pending, stored.Status);
        Assert.Null(stored.ResolvedAt);
    }

    [Fact]
    public async Task CreateAsync_WhenOfferAlreadyPending_DoesntSave()
    {
        // Arrange
        var game = await SeedGameAsync();
        var first = await SeedOfferAsync(game, _now);
        var second = new DrawOffer(game.Id, game.BlackClientId!.Value, _now.AddSeconds(5));

        // Act
        var created = await NewGateway().CreateAsync(second);

        // Assert: the first offer is still the only one.
        Assert.False(created);
        var stored = await NewGateway().GetLatestAsync(game.Id);
        Assert.Equal(first.Id, stored!.Id);
    }

    // GetLatestAsync

    [Fact]
    public async Task GetLatestAsync_WhenNoneFound_ReturnsNull()
    {
        // Arrange
        var game = await SeedGameAsync();

        // Act
        var latest = await NewGateway().GetLatestAsync(game.Id);

        // Assert
        Assert.Null(latest);
    }

    [Fact]
    public async Task GetLatestAsync_WhenManyOffers_ReturnsTheNewest()
    {
        // Arrange: the first offer is closed so a second can be made.
        var game = await SeedGameAsync();
        var first = await SeedOfferAsync(game, _now);
        await NewGateway().ResolveAsync(first.Id, DrawOfferStatus.Rejected, _now.AddSeconds(1));
        var second = await SeedOfferAsync(game, _now.AddMinutes(1));

        // Act
        var latest = await NewGateway().GetLatestAsync(game.Id);

        // Assert
        Assert.Equal(second.Id, latest!.Id);
    }

    // ResolveAsync

    [Fact]
    public async Task ResolveAsync_WhenOfferNotFound_ReturnsFalse()
    {
        // Arrange
        var unknownId = Guid.NewGuid();

        // Act
        var resolved = await NewGateway().ResolveAsync(unknownId, DrawOfferStatus.Rejected, _now);

        // Assert
        Assert.False(resolved);
    }

    [Fact]
    public async Task ResolveAsync_WhenOfferNotPending_ReturnsFalseAndKeepsTheFirstOutcome()
    {
        // Arrange
        var game = await SeedGameAsync();
        var offer = await SeedOfferAsync(game, _now);
        await NewGateway().ResolveAsync(offer.Id, DrawOfferStatus.Rejected, _now.AddSeconds(1));

        // Act
        var resolved = await NewGateway().ResolveAsync(offer.Id, DrawOfferStatus.Withdrawn, _now.AddSeconds(2));

        // Assert
        Assert.False(resolved);
        var stored = await NewGateway().GetLatestAsync(game.Id);
        Assert.Equal(DrawOfferStatus.Rejected, stored!.Status);
        Assert.Equal(_now.AddSeconds(1), stored.ResolvedAt);
    }

    [Fact]
    public async Task ResolveAsync_WhenValid_UpdatesOffer()
    {
        // Arrange
        var game = await SeedGameAsync();
        var offer = await SeedOfferAsync(game, _now);

        // Act
        var resolved = await NewGateway().ResolveAsync(offer.Id, DrawOfferStatus.Withdrawn, _now.AddSeconds(1));

        // Assert
        Assert.True(resolved);
        var stored = await NewGateway().GetLatestAsync(game.Id);
        Assert.Equal(DrawOfferStatus.Withdrawn, stored!.Status);
        Assert.Equal(_now.AddSeconds(1), stored.ResolvedAt);
    }

    // AcceptAsync

    [Fact]
    public async Task AcceptAsync_WhenOfferNotFound_ReturnsFalseAndDoesntEndTheGame()
    {
        // Arrange
        var game = await SeedGameAsync();
        var unsavedOffer = new DrawOffer(game.Id, game.WhiteClientId!.Value, _now);
        game.DrawByAgreement(_now);

        // Act
        var accepted = await NewGateway().AcceptAsync(unsavedOffer, game, _now);

        // Assert
        Assert.False(accepted);
        var stored = await NewGamesGateway().GetGameByIdAsync(game.Id);
        Assert.Equal(GameStatus.InProgress, stored!.Status);
    }

    [Fact]
    public async Task AcceptAsync_WhenOfferNotPending_ReturnsFalseAndDoesntEndTheGame()
    {
        // Arrange: the offer was rejected before the accept.
        var game = await SeedGameAsync();
        var offer = await SeedOfferAsync(game, _now);
        await NewGateway().ResolveAsync(offer.Id, DrawOfferStatus.Rejected, _now.AddSeconds(1));
        game.DrawByAgreement(_now.AddSeconds(2));

        // Act
        var accepted = await NewGateway().AcceptAsync(offer, game, _now.AddSeconds(2));

        // Assert
        Assert.False(accepted);
        var storedGame = await NewGamesGateway().GetGameByIdAsync(game.Id);
        Assert.Equal(GameStatus.InProgress, storedGame!.Status);
        Assert.Equal(DrawOfferStatus.Rejected, storedGame.LatestDrawOffer!.Status);
    }

    [Fact]
    public async Task AcceptAsync_WhenGameNotFound_ReturnsFalseAndLeavesOfferPending()
    {
        // Arrange: a game that was never stored, so the game update matches nothing.
        var game = await SeedGameAsync();
        var offer = await SeedOfferAsync(game, _now);
        var unknownGame = new Game(Guid.NewGuid(), PieceColour.White);
        unknownGame.DrawByAgreement(_now.AddSeconds(1));

        // Act
        var accepted = await NewGateway().AcceptAsync(offer, unknownGame, _now.AddSeconds(1));

        // Assert: the offer update was rolled back.
        Assert.False(accepted);
        var stored = await NewGateway().GetLatestAsync(game.Id);
        Assert.Equal(DrawOfferStatus.Pending, stored!.Status);
        Assert.Null(stored.ResolvedAt);
    }

    [Fact]
    public async Task AcceptAsync_WhenGameAlreadyCompleted_ReturnsFalseAndLeavesOfferPending()
    {
        // Arrange: the game ended in checkmate before the accept.
        var game = await SeedGameAsync();
        var offer = await SeedOfferAsync(game, _now);
        var checkmated = (await NewGamesGateway().GetGameByIdAsync(game.Id))!;
        checkmated.Complete(GameResult.Checkmate, PieceColour.White, _now.AddSeconds(1));
        await NewGamesGateway().CompleteGameAsync(checkmated);
        game.DrawByAgreement(_now.AddSeconds(2));

        // Act
        var accepted = await NewGateway().AcceptAsync(offer, game, _now.AddSeconds(2));

        // Assert: the checkmate stands, and the offer update was rolled back.
        Assert.False(accepted);
        var stored = (await NewGamesGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal(GameResult.Checkmate, stored.Result);
        Assert.Equal(DrawOfferStatus.Pending, stored.LatestDrawOffer!.Status);
    }

    [Fact]
    public async Task AcceptAsync_WhenValid_AcceptsOfferAndCompletesGameAsDraw()
    {
        // Arrange
        var game = await SeedGameAsync();
        var offer = await SeedOfferAsync(game, _now);
        var acceptedAt = _now.AddSeconds(30);
        game.DrawByAgreement(acceptedAt);

        // Act
        var accepted = await NewGateway().AcceptAsync(offer, game, acceptedAt);

        // Assert
        Assert.True(accepted);
        var stored = (await NewGamesGateway().GetGameByIdAsync(game.Id))!;
        Assert.Equal(GameStatus.Completed, stored.Status);
        Assert.Equal(GameResult.DrawByAgreement, stored.Result);
        Assert.Null(stored.WinningPlayerId);
        Assert.Equal(acceptedAt, stored.CompletedAt);
        Assert.Equal(DrawOfferStatus.Accepted, stored.LatestDrawOffer!.Status);
        Assert.Equal(acceptedAt, stored.LatestDrawOffer.ResolvedAt);
    }
}
