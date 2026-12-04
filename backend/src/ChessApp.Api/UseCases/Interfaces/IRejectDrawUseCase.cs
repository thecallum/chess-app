namespace ChessApp.Api.UseCases.Interfaces;

public interface IRejectDrawUseCase
{
    Task<RejectDrawResult> ExecuteAsync(Guid playerId, Guid gameId);
}
