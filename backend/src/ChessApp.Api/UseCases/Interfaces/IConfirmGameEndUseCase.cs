namespace ChessApp.Api.UseCases.Interfaces;

public interface IConfirmGameEndUseCase
{
    Task<ConfirmGameEndResult> ExecuteAsync(Guid playerId, Guid gameId);
}
