using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum OfferDrawError { NotFound, AccessDenied, GameNotActive, OfferAlreadyPending }

public sealed record OfferDrawResult(Game? Game, OfferDrawError? Error);

public sealed class OfferDrawUseCase : IOfferDrawUseCase
{
    private readonly IGamesGateway _gamesGateway;
    private readonly IDrawOffersGateway _drawOffersGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;

    public OfferDrawUseCase(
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

    public async Task<OfferDrawResult> ExecuteAsync(Guid playerId, Guid gameId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return new(null, OfferDrawError.NotFound);
        if (!game.IsParticipant(playerId)) return new(null, OfferDrawError.AccessDenied);

        // The caller's page is behind: send them the current state so they catch up.
        if (!game.IsGameActive())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, OfferDrawError.GameNotActive);
        }

        if (game.LatestDrawOffer is { } latest && latest.IsPending())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, OfferDrawError.OfferAlreadyPending);
        }

        // The unique index decides if two offers arrive at once.
        if (!await _drawOffersGateway.CreateAsync(new DrawOffer(gameId, playerId, now)))
        {
            await _gameNotifier.SendGameStateAsync((await _gamesGateway.GetGameByIdAsync(gameId))!, playerId);
            return new(null, OfferDrawError.OfferAlreadyPending);
        }

        game = (await _gamesGateway.GetGameByIdAsync(gameId))!;
        await _gameNotifier.SendGameStateAsync(game);

        return new(game, null);
    }
}
