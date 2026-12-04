using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum RejectDrawError { NotFound, AccessDenied, GameNotActive, NoPendingOffer }

public sealed record RejectDrawResult(Game? Game, RejectDrawError? Error);

public sealed class RejectDrawUseCase : IRejectDrawUseCase
{
    private readonly IGamesGateway _gamesGateway;
    private readonly IDrawOffersGateway _drawOffersGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;

    public RejectDrawUseCase(
        IGamesGateway gamesGateway,
        IDrawOffersGateway drawOffersGateway,
        TimeProvider timeProvider,
        IGameNotifier gameNotifier)
    {
        _gamesGateway = gamesGateway;
        _drawOffersGateway = drawOffersGateway;
        _timeProvider = timeProvider;
        _gameNotifier = gameNotifier;
    }

    public async Task<RejectDrawResult> ExecuteAsync(Guid playerId, Guid gameId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return new(null, RejectDrawError.NotFound);
        if (!game.IsParticipant(playerId)) return new(null, RejectDrawError.AccessDenied);

        // The caller's page is behind: send them the current state so they catch up.
        if (!game.IsGameActive())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, RejectDrawError.GameNotActive);
        }

        if (game.LatestDrawOffer is not { } offer || !offer.IsPending())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, RejectDrawError.NoPendingOffer);
        }

        // Only the opponent can reject.
        if (offer.OfferedById == playerId) return new(null, RejectDrawError.AccessDenied);

        if (!await _drawOffersGateway.ResolveAsync(offer.Id, DrawOfferStatus.Rejected, now))
        {
            await _gameNotifier.SendGameStateAsync((await _gamesGateway.GetGameByIdAsync(gameId))!, playerId);
            return new(null, RejectDrawError.NoPendingOffer);
        }

        game = (await _gamesGateway.GetGameByIdAsync(gameId))!;
        await _gameNotifier.SendGameStateAsync(game);

        return new(game, null);
    }
}
