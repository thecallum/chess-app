using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using Moq;

namespace ChessApp.Api.Tests.UseCases;

public class GetMyGamesUseCaseTests
{
    private readonly Mock<IGamesGateway> _gateway = new();

    private readonly Guid _playerId = Guid.NewGuid();

    private GetMyGamesUseCase NewUseCase() => new(_gateway.Object);

    [Fact]
    public async Task Execute_ReturnsThePlayersGames()
    {
        // Arrange
        var games = new List<Game> { new(_playerId, PieceColour.White, "ABC") };
        _gateway.Setup(g => g.GetGamesForPlayerAsync(_playerId, 20)).ReturnsAsync(games);

        // Act
        var result = await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        Assert.Equal(games, result);
    }

    [Fact]
    public async Task Execute_WhenPlayerHasNoGames_ReturnsEmptyList()
    {
        // Arrange
        _gateway.Setup(g => g.GetGamesForPlayerAsync(_playerId, 20)).ReturnsAsync([]);

        // Act
        var result = await NewUseCase().ExecuteAsync(_playerId);

        // Assert
        Assert.Empty(result);
    }
}
