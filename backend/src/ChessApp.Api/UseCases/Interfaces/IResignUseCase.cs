namespace ChessApp.Api.UseCases.Interfaces;

public interface IResignUseCase
{
    Task<ResignResult> ExecuteAsync(Guid playerId, Guid gameId);
}
