namespace ChessApp.Api.UseCases.Interfaces;

public interface IJoinQueueUseCase
{
    Task<JoinQueueError?> ExecuteAsync(Guid playerId);
}
