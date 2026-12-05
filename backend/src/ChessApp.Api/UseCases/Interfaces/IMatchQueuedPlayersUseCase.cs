namespace ChessApp.Api.UseCases.Interfaces;

public interface IMatchQueuedPlayersUseCase
{
    /// <summary>Pairs the waiting players, oldest first. Returns the number of games created.</summary>
    Task<int> ExecuteAsync();
}
