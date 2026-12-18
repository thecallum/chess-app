namespace ChessApp.Api.UseCases.Interfaces;

public interface IAbortGameUseCase
{
    Task<AbortGameResult> ExecuteAsync(Guid playerId, Guid gameId);
}
