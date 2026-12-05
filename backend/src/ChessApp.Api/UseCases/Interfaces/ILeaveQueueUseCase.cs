namespace ChessApp.Api.UseCases.Interfaces;

public interface ILeaveQueueUseCase
{
    /// <summary>Removes the player from the queue. Returns false if they weren't in it.</summary>
    Task<bool> ExecuteAsync(Guid playerId);
}
