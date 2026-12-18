using ChessApp.Api.Auth;
using ChessApp.Api.UseCases;
using ChessApp.Api.UseCases.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ChessApp.Api.Hubs;

// The matchmaking queue. Being connected doesn't put you in the queue: JoinQueue does.
// The server sends QueueUpdated (players waiting) and MatchFound (game id) from the use cases
// and the scheduler, so none of the methods here send anything to the caller on success.
[Authorize]
public class QueueHub : Hub
{
    private readonly IJoinQueueUseCase _joinQueueUseCase;
    private readonly ILeaveQueueUseCase _leaveQueueUseCase;
    private readonly IGetQueueSizeUseCase _getQueueSizeUseCase;

    public QueueHub(
        IJoinQueueUseCase joinQueueUseCase,
        ILeaveQueueUseCase leaveQueueUseCase,
        IGetQueueSizeUseCase getQueueSizeUseCase)
    {
        _joinQueueUseCase = joinQueueUseCase;
        _leaveQueueUseCase = leaveQueueUseCase;
        _getQueueSizeUseCase = getQueueSizeUseCase;
    }

    // Sends the caller the current count, so the page is right on arrival.
    public override async Task OnConnectedAsync()
    {
        var playersWaiting = await _getQueueSizeUseCase.ExecuteAsync();

        await Clients.Caller.SendAsync("QueueUpdated", new { playersWaiting });
        await base.OnConnectedAsync();
    }

    // A closed connection takes the player out of the queue. A player with two tabs open has one
    // row, so closing either tab removes it.
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _leaveQueueUseCase.ExecuteAsync(Context.User!.PlayerId());

        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinQueue()
    {
        var error = await _joinQueueUseCase.ExecuteAsync(Context.User!.PlayerId());

        if (error == JoinQueueError.AlreadyInQueue) throw new HubException("already_queued");

        if (error == JoinQueueError.AlreadyInGame) throw new HubException("already_in_game");
    }

    public async Task LeaveQueue()
    {
        await _leaveQueueUseCase.ExecuteAsync(Context.User!.PlayerId());
    }
}
