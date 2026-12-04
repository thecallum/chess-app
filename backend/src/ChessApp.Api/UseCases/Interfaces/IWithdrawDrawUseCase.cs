namespace ChessApp.Api.UseCases.Interfaces;

public interface IWithdrawDrawUseCase
{
    Task<WithdrawDrawResult> ExecuteAsync(Guid playerId, Guid gameId);
}
