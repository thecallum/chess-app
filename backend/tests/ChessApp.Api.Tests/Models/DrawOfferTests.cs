using ChessApp.Api.Models;

namespace ChessApp.Api.Tests.Models;

public class DrawOfferTests
{
    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void IsPending_WhenNewlyCreated_ReturnsTrue()
    {
        // Arrange
        var offer = new DrawOffer(Guid.NewGuid(), Guid.NewGuid(), _now);

        // Act
        var result = offer.IsPending();

        // Assert
        Assert.True(result);
    }

    [Theory]
    [InlineData(DrawOfferStatus.Accepted)]
    [InlineData(DrawOfferStatus.Rejected)]
    [InlineData(DrawOfferStatus.Withdrawn)]
    public void IsPending_WhenResolved_ReturnsFalse(DrawOfferStatus status)
    {
        // Arrange
        var offer = new DrawOffer(Guid.NewGuid(), Guid.NewGuid(), _now) { Status = status };

        // Act
        var result = offer.IsPending();

        // Assert
        Assert.False(result);
    }
}
