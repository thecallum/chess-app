using ChessApp.Api.Models;

namespace ChessApp.Api.UseCases.Interfaces;

public interface IGetMyGamesUseCase
{
    Task<List<Game>> ExecuteAsync(Guid playerId);
}
