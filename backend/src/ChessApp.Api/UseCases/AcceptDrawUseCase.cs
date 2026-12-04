using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum AcceptDrawError { NotFound, AccessDenied, GameNotActive, NoPendingOffer }

public sealed record AcceptDrawResult(Game? Game, AcceptDrawError? Error);

public sealed class AcceptDrawUseCase : IAcceptDrawUseCase
{
    private readonly IGamesGateway _gamesGateway;
    private readonly IDrawOffersGateway _drawOffersGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;

    public AcceptDrawUseCase(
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

    public async Task<AcceptDrawResult> ExecuteAsync(Guid playerId, Guid gameId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return new(null, AcceptDrawError.NotFound);
        if (!game.IsParticipant(playerId)) return new(null, AcceptDrawError.AccessDenied);

        // The caller's page is behind: send them the current state so they catch up.
        if (!game.IsGameActive())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, AcceptDrawError.GameNotActive);
        }

        if (game.LatestDrawOffer is not { } offer || !offer.IsPending())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, AcceptDrawError.NoPendingOffer);
        }

        // Only the opponent can accept.
        if (offer.OfferedById == playerId) return new(null, AcceptDrawError.AccessDenied);

        game.DrawByAgreement(now);

        // False means the offer was closed (a move rejected it) or the game finished first.
        if (!await _drawOffersGateway.AcceptAsync(offer, game, now))
        {
            var current = (await _gamesGateway.GetGameByIdAsync(gameId))!;
            await _gameNotifier.SendGameStateAsync(current, playerId);
            return new(null, current.IsGameActive() ? AcceptDrawError.NoPendingOffer : AcceptDrawError.GameNotActive);
        }

        // Only the result was saved, so send the stored position.
        game = (await _gamesGateway.GetGameByIdAsync(gameId))!;
        await _gameNotifier.SendGameStateAsync(game);

        return new(game, null);
    }
}
