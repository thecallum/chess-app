namespace ChessApp.Api.UseCases.Interfaces;

public interface IEndTimedOutGamesUseCase
{
    /// <summary>Ends every game whose player to move has run out of time. Returns how many it ended.</summary>
    Task<int> ExecuteAsync();
}
