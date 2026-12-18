using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Microsoft.Extensions.Logging;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

public class MatchQueuedPlayersUseCaseTests
{
    private readonly Mock<IQueueGateway> _queue = new();
    private readonly Mock<IChessEngine> _chessEngine = new();
    private readonly Mock<IQueueNotifier> _queueNotifier = new();
    private readonly Mock<IQueuePresence> _queuePresence = new();
    private readonly Mock<ILogger<MatchQueuedPlayersUseCase>> _logger = new();

    private MatchQueuedPlayersUseCase NewMatchQueuedPlayersUseCase()
    {
        _chessEngine.Setup(e => e.InitGame()).Returns("start-position");
        _queuePresence.Setup(p => p.CanMatch).Returns(true);
        return new(_queue.Object, _chessEngine.Object, _queueNotifier.Object, _queuePresence.Object, _logger.Object);
    }

    private void SetupWaiting(params Guid[] playerIds) =>
        _queue.Setup(q => q.GetWaitingPlayerIdsAsync()).ReturnsAsync([.. playerIds]);

    // Every game handed to CreateMatchAsync is added to the list, and the match succeeds.
    private List<Game> SetupMatchesSucceed()
    {
        var games = new List<Game>();
        _queue.Setup(q => q.CreateMatchAsync(It.IsAny<Game>()))
            .Callback<Game>(games.Add)
            .ReturnsAsync(true);
        return games;
    }

    private void VerifyNoNotifications()
    {
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
        _queueNotifier.Verify(n => n.SendQueueUpdatedAsync(It.IsAny<int>()), Times.Never);
    }

    // When too few players are waiting

    [Fact]
    public async Task Execute_WhenCannotMatch_ReturnsZero()
    {
        // Arrange
        var useCase = NewMatchQueuedPlayersUseCase();
        _queuePresence.Setup(p => p.CanMatch).Returns(false);

        // Act
        var matchedCount = await useCase.ExecuteAsync();

        // Assert
        Assert.Equal(0, matchedCount);
        _queue.Verify(q => q.GetWaitingPlayerIdsAsync(), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenCanMatch_ReadsTheQueue()
    {
        // Arrange
        SetupWaiting();

        // Act
        await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert
        _queue.Verify(q => q.GetWaitingPlayerIdsAsync(), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenPlayersAreMatched_RemovesThemFromPresence()
    {
        // Arrange
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        SetupWaiting(first, second);
        SetupMatchesSucceed();

        // Act
        await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert
        _queuePresence.Verify(p => p.Remove(first), Times.Once);
        _queuePresence.Verify(p => p.Remove(second), Times.Once);
    }

    // When the queue is empty

    [Fact]
    public async Task Execute_WhenQueueIsEmpty_DoesNothing()
    {
        // Arrange
        SetupWaiting();

        // Act
        var matchedCount = await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(0, matchedCount);
        _queue.Verify(q => q.CreateMatchAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenQueueIsEmpty_DoesNotSendNotifications()
    {
        // Arrange
        SetupWaiting();

        // Act
        await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert
        VerifyNoNotifications();
    }

    // When there is one player

    [Fact]
    public async Task Execute_WhenOnePlayer_DoesNothing()
    {
        // Arrange
        SetupWaiting(Guid.NewGuid());

        // Act
        var matchedCount = await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(0, matchedCount);
        _queue.Verify(q => q.CreateMatchAsync(It.IsAny<Game>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WhenOnePlayer_DoesNotSendNotifications()
    {
        // Arrange
        SetupWaiting(Guid.NewGuid());

        // Act
        await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert: nothing changed, so there is nothing to tell anyone.
        VerifyNoNotifications();
    }

    // When there are two players

    [Fact]
    public async Task Execute_WhenTwoPlayers_ChoosesColoursAtRandom()
    {
        // Arrange: match the same two players many times and record who got white.
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        SetupWaiting(first, second);
        var games = SetupMatchesSucceed();

        // Act
        for (var i = 0; i < 100; i++)
        {
            await NewMatchQueuedPlayersUseCase().ExecuteAsync();
        }

        // Assert: each game seats both players on opposite colours, and each player got white
        // at least once. With a fair coin, 100 games all going one way is about 1 in 10^30.
        Assert.All(games, game =>
        {
            Assert.Equal(
                new HashSet<Guid> { first, second },
                new HashSet<Guid> { game.WhiteClientId!.Value, game.BlackClientId!.Value });
            Assert.NotEqual(game.WhiteClientId, game.BlackClientId);
        });
        Assert.Contains(games, game => game.WhiteClientId == first);
        Assert.Contains(games, game => game.WhiteClientId == second);
    }

    [Fact]
    public async Task Execute_WhenCreatingTheGameFails_ReturnsZero()
    {
        // Arrange: a player left after the queue was read.
        SetupWaiting(Guid.NewGuid(), Guid.NewGuid());
        _queue.Setup(q => q.CreateMatchAsync(It.IsAny<Game>())).ReturnsAsync(false);

        // Act
        var matchedCount = await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(0, matchedCount);
    }

    [Fact]
    public async Task Execute_WhenCreatingTheGameFails_DoesNotSendNotifications()
    {
        // Arrange
        SetupWaiting(Guid.NewGuid(), Guid.NewGuid());
        _queue.Setup(q => q.CreateMatchAsync(It.IsAny<Game>())).ReturnsAsync(false);

        // Act
        await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert
        VerifyNoNotifications();
    }

    // When a game is created successfully

    [Fact]
    public async Task Execute_WhenGameCreated_SendsMatchFoundToBothPlayers()
    {
        // Arrange
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        SetupWaiting(first, second);
        var games = SetupMatchesSucceed();

        // Act
        var matchedCount = await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert
        Assert.Equal(1, matchedCount);
        var game = Assert.Single(games);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(first, game.Id), Times.Once);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(second, game.Id), Times.Once);
    }

    // When there are multiple players

    [Fact]
    public async Task Execute_WhenAMatchFails_ContinuesWithTheNextPair()
    {
        // Arrange: the first pair fails and the second succeeds.
        var firstPair = (Guid.NewGuid(), Guid.NewGuid());
        var secondPair = (Guid.NewGuid(), Guid.NewGuid());
        SetupWaiting(firstPair.Item1, firstPair.Item2, secondPair.Item1, secondPair.Item2);
        var games = new List<Game>();
        _queue.Setup(q => q.CreateMatchAsync(It.IsAny<Game>()))
            .ReturnsAsync((Game game) =>
            {
                games.Add(game);
                return games.Count == 2;
            });

        // Act
        var matchedCount = await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert: both pairs were tried, and only the second was told.
        Assert.Equal(1, matchedCount);
        Assert.Equal(2, games.Count);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(firstPair.Item1, It.IsAny<Guid>()), Times.Never);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(firstPair.Item2, It.IsAny<Guid>()), Times.Never);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(secondPair.Item1, games[1].Id), Times.Once);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(secondPair.Item2, games[1].Id), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenMatchingAPairThrows_LogsItAndContinuesWithTheNextPair()
    {
        // Arrange: the first pair throws and the second succeeds.
        var firstPair = (Guid.NewGuid(), Guid.NewGuid());
        var secondPair = (Guid.NewGuid(), Guid.NewGuid());
        SetupWaiting(firstPair.Item1, firstPair.Item2, secondPair.Item1, secondPair.Item2);
        var games = new List<Game>();
        _queue.Setup(q => q.CreateMatchAsync(It.IsAny<Game>()))
            .ReturnsAsync((Game game) =>
            {
                games.Add(game);
                if (games.Count == 1) throw new InvalidOperationException("boom");
                return true;
            });

        // Act
        var matchedCount = await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert: the error is logged, and the second pair is still matched and told.
        Assert.Equal(1, matchedCount);
        Assert.Equal(2, games.Count);
        _logger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<InvalidOperationException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(firstPair.Item1, It.IsAny<Guid>()), Times.Never);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(secondPair.Item1, games[1].Id), Times.Once);
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(secondPair.Item2, games[1].Id), Times.Once);
    }

    [Fact]
    public async Task Execute_WhenOddNumberOfPlayers_LeavesTheLastPlayerWaiting()
    {
        // Arrange
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var oddOneOut = Guid.NewGuid();
        SetupWaiting(first, second, oddOneOut);
        var games = SetupMatchesSucceed();

        // Act
        var matchedCount = await NewMatchQueuedPlayersUseCase().ExecuteAsync();

        // Assert: one game for the first two, and nothing for the last.
        Assert.Equal(1, matchedCount);
        var game = Assert.Single(games);
        Assert.False(game.IsParticipant(oddOneOut));
        _queueNotifier.Verify(n => n.SendMatchFoundAsync(oddOneOut, It.IsAny<Guid>()), Times.Never);
    }
}
