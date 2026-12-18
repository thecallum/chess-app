using System.Threading.Tasks;
using ChessApp.Api.Auth;
using ChessApp.Api.Hubs.Responses;
using ChessApp.Api.Models;
using ChessApp.Api.UseCases;
using ChessApp.Api.UseCases.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ChessApp.Api.Hubs;

// public record MoveMessage(string From);

[Authorize]
public class GameHub : Hub
{
    private readonly ILogger<GameHub> _logger;
    private readonly IConnectToGameUseCase _connectToGameUseCase;
    private readonly ISendMoveUseCase _sendMoveUseCase;
    private readonly IConfirmGameEndUseCase _confirmGameEndUseCase;
    private readonly IResignUseCase _resignUseCase;
    private readonly IAbortGameUseCase _abortGameUseCase;
    private readonly IOfferDrawUseCase _offerDrawUseCase;
    private readonly IAcceptDrawUseCase _acceptDrawUseCase;
    private readonly IRejectDrawUseCase _rejectDrawUseCase;
    private readonly IWithdrawDrawUseCase _withdrawDrawUseCase;

    public GameHub(
        ILogger<GameHub> logger,
        IConnectToGameUseCase connectToGameUseCase,
        ISendMoveUseCase sendMoveUseCase,
        IConfirmGameEndUseCase confirmGameEndUseCase,
        IResignUseCase resignUseCase,
        IAbortGameUseCase abortGameUseCase,
        IOfferDrawUseCase offerDrawUseCase,
        IAcceptDrawUseCase acceptDrawUseCase,
        IRejectDrawUseCase rejectDrawUseCase,
        IWithdrawDrawUseCase withdrawDrawUseCase)
    {
        _logger = logger;
        _connectToGameUseCase = connectToGameUseCase;
        _sendMoveUseCase = sendMoveUseCase;
        _confirmGameEndUseCase = confirmGameEndUseCase;
        _resignUseCase = resignUseCase;
        _abortGameUseCase = abortGameUseCase;
        _offerDrawUseCase = offerDrawUseCase;
        _acceptDrawUseCase = acceptDrawUseCase;
        _rejectDrawUseCase = rejectDrawUseCase;
        _withdrawDrawUseCase = withdrawDrawUseCase;
    }

    private static string Group(Guid gameId) => $"game:{gameId}";

    // Resign, abort, an accepted draw, a timeout and a finished game all end up here.
    private void LogGameEnded(Game? game)
    {
        if (game is null || game.Status != GameStatus.Completed) return;

        _logger.LogInformation(
            "Game {GameId} ended: {Result}, winner {WinningPlayerId}", game.Id, game.Result, game.WinningPlayerId);
    }

    // Rejections are normal client mistakes, so they stay at Debug.
    private void LogRejected(string action, Guid playerId, Guid gameId, object? error)
    {
        if (error is null) return;

        _logger.LogDebug("{Action} rejected for player {PlayerId} in game {GameId}: {Error}", action, playerId, gameId, error);
    }

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("Connection {ConnectionId} connected", Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await base.OnDisconnectedAsync(exception);
    }

    // Seats this connection in the game's group if the guest is a player in it,
    // then sends the current game state to the caller only.
    public async Task ConnectToGame(Guid gameId)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _connectToGameUseCase.ExecuteAsync(playerId, gameId);
        LogRejected("ConnectToGame", playerId, gameId, result.Error);

        if (result.Error == ConnectToGameError.NotFound) throw new HubException("not_found");
        if (result.Error is not null) throw new HubException("access_denied");

        await Groups.AddToGroupAsync(Context.ConnectionId, Group(gameId));

        await Clients.Caller.SendAsync("GameState", GameStateResponseFactory.Create(result.Game!));
    }

    // Only handles the request. The use case sends both players the new GameState,
    // so a successful call just returns, and that's the sender's confirmation.
    public async Task SendMove(Guid gameId, int moveId, string move)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _sendMoveUseCase.ExecuteAsync(playerId, gameId, moveId, move);
        LogRejected("SendMove", playerId, gameId, result.Error);
        LogGameEnded(result.Game);
        if (result.Error == SendMoveError.NotFound) throw new HubException("not_found");

        // Already played (a double click or retry). The use case re-sent the state.
        if (result.Error == SendMoveError.RepeatedMove) return;

        if (result.Error == SendMoveError.GameNotActive) throw new HubException("game_not_active");
        if (result.Error == SendMoveError.StaleMove) throw new HubException("stale_move");
        if (result.Error == SendMoveError.NotYourTurn) throw new HubException("not_your_turn");
        if (result.Error == SendMoveError.OutOfTime) throw new HubException("out_of_time");
        if (result.Error == SendMoveError.IllegalMove) throw new HubException("illegal_move");
        if (result.Error is not null) throw new HubException("access_denied");
    }

    // Called when a client's clock hits zero. The use case sends the resulting state,
    // so a successful call just returns.
    public async Task ConfirmGameEnd(Guid gameId)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _confirmGameEndUseCase.ExecuteAsync(playerId, gameId);
        LogRejected("ConfirmGameEnd", playerId, gameId, result.Error);

        if (result.Error == ConfirmGameEndError.NotFound) throw new HubException("not_found");
        if (result.Error is not null) throw new HubException("access_denied");
    }

    // The use case sends both players the completed GameState, so a successful call just returns.
    public async Task Resign(Guid gameId)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _resignUseCase.ExecuteAsync(playerId, gameId);
        LogRejected("Resign", playerId, gameId, result.Error);
        LogGameEnded(result.Game);

        if (result.Error == ResignError.NotFound) throw new HubException("not_found");
        if (result.Error == ResignError.GameNotActive) throw new HubException("game_not_active");
        if (result.Error is not null) throw new HubException("access_denied");
    }

    // The host ends a game that's still waiting for an opponent. The use case sends the
    // completed GameState, so a successful call just returns.
    public async Task AbortGame(Guid gameId)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _abortGameUseCase.ExecuteAsync(playerId, gameId);
        LogRejected("AbortGame", playerId, gameId, result.Error);
        LogGameEnded(result.Game);

        if (result.Error == AbortGameError.NotFound) throw new HubException("not_found");
        if (result.Error == AbortGameError.GameNotWaiting) throw new HubException("game_not_waiting");
        if (result.Error is not null) throw new HubException("access_denied");
    }

    // The draw methods below don't return anything: the use case sends both players the new
    // GameState, with the offer's status in it.
    public async Task OfferDraw(Guid gameId)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _offerDrawUseCase.ExecuteAsync(playerId, gameId);
        LogRejected("OfferDraw", playerId, gameId, result.Error);
        LogGameEnded(result.Game);
        if (result.Error is null) _logger.LogInformation("Player {PlayerId} offered a draw in game {GameId}", playerId, gameId);

        if (result.Error == OfferDrawError.NotFound) throw new HubException("not_found");
        if (result.Error == OfferDrawError.GameNotActive) throw new HubException("game_not_active");
        if (result.Error == OfferDrawError.OfferAlreadyPending) throw new HubException("offer_already_pending");
        if (result.Error is not null) throw new HubException("access_denied");
    }

    public async Task AcceptDraw(Guid gameId)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _acceptDrawUseCase.ExecuteAsync(playerId, gameId);
        LogRejected("AcceptDraw", playerId, gameId, result.Error);
        LogGameEnded(result.Game);

        if (result.Error == AcceptDrawError.NotFound) throw new HubException("not_found");
        if (result.Error == AcceptDrawError.GameNotActive) throw new HubException("game_not_active");
        if (result.Error == AcceptDrawError.NoPendingOffer) throw new HubException("no_pending_offer");
        if (result.Error is not null) throw new HubException("access_denied");
    }

    public async Task RejectDraw(Guid gameId)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _rejectDrawUseCase.ExecuteAsync(playerId, gameId);
        LogRejected("RejectDraw", playerId, gameId, result.Error);
        LogGameEnded(result.Game);

        if (result.Error == RejectDrawError.NotFound) throw new HubException("not_found");
        if (result.Error == RejectDrawError.GameNotActive) throw new HubException("game_not_active");
        if (result.Error == RejectDrawError.NoPendingOffer) throw new HubException("no_pending_offer");
        if (result.Error is not null) throw new HubException("access_denied");
    }

    public async Task WithdrawDraw(Guid gameId)
    {
        var playerId = Context.User!.PlayerId();

        var result = await _withdrawDrawUseCase.ExecuteAsync(playerId, gameId);
        LogRejected("WithdrawDraw", playerId, gameId, result.Error);
        LogGameEnded(result.Game);

        if (result.Error == WithdrawDrawError.NotFound) throw new HubException("not_found");
        if (result.Error == WithdrawDrawError.GameNotActive) throw new HubException("game_not_active");
        if (result.Error == WithdrawDrawError.NoPendingOffer) throw new HubException("no_pending_offer");
        if (result.Error is not null) throw new HubException("access_denied");
    }
}
