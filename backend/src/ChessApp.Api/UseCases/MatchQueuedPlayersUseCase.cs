using System.Security.Cryptography;
using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

// Run by the scheduler. Reads the queue once and takes the players two at a time. A pair that
// can't be matched is skipped, and its players are tried again on the next run.
public sealed class MatchQueuedPlayersUseCase : IMatchQueuedPlayersUseCase
{
    private readonly IQueueGateway _queue;
    private readonly IChessEngine _chessEngine;
    private readonly IQueueNotifier _queueNotifier;
    private readonly IQueuePresence _queuePresence;
    private readonly ILogger<MatchQueuedPlayersUseCase> _logger;

    public MatchQueuedPlayersUseCase(
        IQueueGateway queue,
        IChessEngine chessEngine,
        IQueueNotifier queueNotifier,
        IQueuePresence queuePresence,
        ILogger<MatchQueuedPlayersUseCase> logger)
    {
        _queue = queue;
        _chessEngine = chessEngine;
        _queueNotifier = queueNotifier;
        _queuePresence = queuePresence;
        _logger = logger;
    }

    public async Task<int> ExecuteAsync()
    {
        // Nobody to pair, so don't read the database. This lets an idle queue leave it asleep.
        if (!_queuePresence.CanMatch)
        {
            _logger.LogDebug("Skipping matchmaking, fewer than two players are waiting");
            return 0;
        }

        var playerIds = await _queue.GetWaitingPlayerIdsAsync();

        var matchedCount = 0;
        foreach (var pair in playerIds.Chunk(2))
        {
            // A short batch is the odd player out, and it's always the last. They stay waiting.
            if (pair.Length != 2) break;


            // An unexpected error on one pair shouldn't stop the rest of the queue being matched.
            try
            {
                if (await MatchAsync(pair[0], pair[1])) matchedCount++;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to match players {First} and {Second}", pair[0], pair[1]);
            }
        }

        if (matchedCount > 0)
        {
            var playersWaiting = await _queue.CountAsync();
            await _queueNotifier.SendQueueUpdatedAsync(playersWaiting);
        }

        return matchedCount;
    }

    private async Task<bool> MatchAsync(Guid first, Guid second)
    {
        var firstIsWhite = RandomNumberGenerator.GetInt32(2) == 0;
        var whiteId = firstIsWhite ? first : second;
        var blackId = firstIsWhite ? second : first;

        var game = new Game(whiteId, PieceColour.White)
        {
            BlackClientId = blackId,
            Status = GameStatus.WaitingForFirstMove,
            GameState = _chessEngine.InitGame(),
        };

        // False means a player left after the queue was read.
        if (!await _queue.CreateMatchAsync(game)) return false;

        _queuePresence.Remove(first);
        _queuePresence.Remove(second);

        // The game is committed, so a failed send isn't retried. A client that missed it finds the
        // game by checking for an active game when it reconnects.
        _logger.LogInformation("Matched players {WhiteId} and {BlackId} in game {GameId}", whiteId, blackId, game.Id);

        await _queueNotifier.SendMatchFoundAsync(whiteId, game.Id);
        await _queueNotifier.SendMatchFoundAsync(blackId, game.Id);

        return true;
    }
}
