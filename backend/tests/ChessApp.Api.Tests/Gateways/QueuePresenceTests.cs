using ChessApp.Api.Gateways;

namespace ChessApp.Api.Tests.Gateways;

public class QueuePresenceTests
{
    [Fact]
    public void CanMatch_IsFalse_WhenNobodyIsWaiting()
    {
        // Arrange
        var presence = new QueuePresence();

        // Act
        var canMatch = presence.CanMatch;

        // Assert
        Assert.False(canMatch);
    }

    [Fact]
    public void CanMatch_IsFalse_WhenOnePlayerIsWaiting()
    {
        // Arrange
        var presence = new QueuePresence();
        presence.Add(Guid.NewGuid());

        // Act
        var canMatch = presence.CanMatch;

        // Assert
        Assert.False(canMatch);
    }

    [Fact]
    public void CanMatch_IsTrue_WhenTwoPlayersAreWaiting()
    {
        // Arrange
        var presence = new QueuePresence();
        presence.Add(Guid.NewGuid());
        presence.Add(Guid.NewGuid());

        // Act
        var canMatch = presence.CanMatch;

        // Assert
        Assert.True(canMatch);
    }

    [Fact]
    public void Add_CountsAPlayerOnce_WhenAddedTwice()
    {
        // Arrange
        var presence = new QueuePresence();
        var playerId = Guid.NewGuid();
        presence.Add(playerId);
        presence.Add(playerId);

        // Act
        var canMatch = presence.CanMatch;

        // Assert
        Assert.False(canMatch);
    }

    [Fact]
    public void Remove_TakesThePlayerOut()
    {
        // Arrange
        var presence = new QueuePresence();
        var playerId = Guid.NewGuid();
        presence.Add(playerId);
        presence.Add(Guid.NewGuid());

        // Act
        presence.Remove(playerId);
        var canMatch = presence.CanMatch;

        // Assert
        Assert.False(canMatch);
    }

    [Fact]
    public void Remove_DoesNothing_WhenThePlayerWasNeverAdded()
    {
        // Arrange
        var presence = new QueuePresence();
        presence.Add(Guid.NewGuid());
        presence.Add(Guid.NewGuid());

        // Act
        presence.Remove(Guid.NewGuid());
        var canMatch = presence.CanMatch;

        // Assert
        Assert.True(canMatch);
    }

    [Fact]
    public async Task AddAndRemove_StayConsistent_WhenCalledFromManyThreads()
    {
        // Arrange
        var presence = new QueuePresence();
        var playerIds = Enumerable.Range(0, 1000).Select(_ => Guid.NewGuid()).ToList();

        // Act
        await Task.WhenAll(playerIds.Select(id => Task.Run(() => presence.Add(id))));
        var canMatchAfterAdds = presence.CanMatch;
        await Task.WhenAll(playerIds.Select(id => Task.Run(() => presence.Remove(id))));
        var canMatchAfterRemoves = presence.CanMatch;

        // Assert
        Assert.True(canMatchAfterAdds);
        Assert.False(canMatchAfterRemoves);
    }
}
