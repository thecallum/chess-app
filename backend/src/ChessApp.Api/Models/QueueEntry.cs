namespace ChessApp.Api.Models;

// A player waiting to be matched. Id is assigned by the database and gives join order.
public sealed class QueueEntry
{
    public long Id { get; set; }
    public Guid PlayerId { get; set; }
}
