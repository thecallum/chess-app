using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public sealed class GetMyGamesUseCase(IGamesGateway games) : IGetMyGamesUseCase
{
    private const int MaxGames = 20;

    public Task<List<Game>> ExecuteAsync(Guid playerId) => games.GetGamesForPlayerAsync(playerId, MaxGames);
}
