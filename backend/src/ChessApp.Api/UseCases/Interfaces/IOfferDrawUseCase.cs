namespace ChessApp.Api.UseCases.Interfaces;

public interface IOfferDrawUseCase
{
    Task<OfferDrawResult> ExecuteAsync(Guid playerId, Guid gameId);
}
