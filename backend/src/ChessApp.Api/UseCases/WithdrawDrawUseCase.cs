using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public enum WithdrawDrawError { NotFound, AccessDenied, GameNotActive, NoPendingOffer }

public sealed record WithdrawDrawResult(Game? Game, WithdrawDrawError? Error);

public sealed class WithdrawDrawUseCase : IWithdrawDrawUseCase
{
    private readonly IGamesGateway _gamesGateway;
    private readonly IDrawOffersGateway _drawOffersGateway;
    private readonly TimeProvider _timeProvider;
    private readonly IGameNotifier _gameNotifier;

    public WithdrawDrawUseCase(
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

    public async Task<WithdrawDrawResult> ExecuteAsync(Guid playerId, Guid gameId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var game = await _gamesGateway.GetGameByIdAsync(gameId);
        if (game is null) return new(null, WithdrawDrawError.NotFound);
        if (!game.IsParticipant(playerId)) return new(null, WithdrawDrawError.AccessDenied);

        // The caller's page is behind: send them the current state so they catch up.
        if (!game.IsGameActive())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, WithdrawDrawError.GameNotActive);
        }

        if (game.LatestDrawOffer is not { } offer || !offer.IsPending())
        {
            await _gameNotifier.SendGameStateAsync(game, playerId);
            return new(null, WithdrawDrawError.NoPendingOffer);
        }

        // Only the offerer can withdraw.
        if (offer.OfferedById != playerId) return new(null, WithdrawDrawError.AccessDenied);

        if (!await _drawOffersGateway.ResolveAsync(offer.Id, DrawOfferStatus.Withdrawn, now))
        {
            await _gameNotifier.SendGameStateAsync((await _gamesGateway.GetGameByIdAsync(gameId))!, playerId);
            return new(null, WithdrawDrawError.NoPendingOffer);
        }

        game = (await _gamesGateway.GetGameByIdAsync(gameId))!;
        await _gameNotifier.SendGameStateAsync(game);

        return new(game, null);
    }
}
