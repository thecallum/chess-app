namespace ChessApp.Api.UseCases.Interfaces;

public interface IAcceptDrawUseCase
{
    Task<AcceptDrawResult> ExecuteAsync(Guid playerId, Guid gameId);
}
