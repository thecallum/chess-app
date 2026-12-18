namespace ChessApp.Api.UseCases.Interfaces;

public interface IEndStaleGamesUseCase
{
    /// <summary>Ends every game that never started and is more than a day old. Returns how many it ended.</summary>
    Task<int> ExecuteAsync();
}
