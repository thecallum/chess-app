import { LoaderCircle } from "lucide-react";
import type { Game } from "~/lib/api";
import { ChessBoard } from "./chess-board";
import { ConnectionMenu } from "./connection-menu";
import { DrawControls } from "./draw-controls";
import { GameOverMenu } from "./game-over-menu";
import { GameMenu } from "./game-menu";
import { GameStatusBar } from "./game-status-bar";
import { GameTimer } from "./game-timer";
import { ResignButton } from "./resign-button";
import { WaitingForOpponent } from "./waiting-for-opponent";
import type { GameSession } from "../hooks/use-game-session";
import { useLiveGame } from "../hooks/use-live-game";

const emptyBoard = "8/8/8/8/8/8/8/8 w - - 0 1";

// The game being played, driven by useLiveGame. The game is undefined while it loads.
export function LiveGame({
  game,
  session,
}: {
  game: Game | undefined;
  session: GameSession;
}) {
  const {
    state,
    optimisticState,
    connectionStatus,
    turn,
    inCheck,
    canMove,
    canResign,
    canOfferDraw,
    canWithdrawDraw,
    canRespondToDraw,
    drawWasDeclined,
    play,
    confirmGameEnd,
    resign,
    abortGame,
    offerDraw,
    acceptDraw,
    rejectDraw,
    withdrawDraw,
  } = useLiveGame(game, session);

  // Not known until the game loads. Until then the board shows from white's side.
  const colour = game?.colour ?? "white";

  return (
    <>
      {/* The status from the page load until the hub sends its own, so the
          invite panel shows straight away and goes when the opponent joins. */}
      {game && (optimisticState?.status ?? game.status) === "waiting" && (
        <WaitingForOpponent game={game} onAbort={abortGame} />
      )}
      <div className="mx-auto grid w-full max-w-[calc(100dvh-18rem)] grid-rows-[auto_auto] gap-2 sm:max-w-[calc(100dvh-19.5rem)]">
        <div className="flex flex-col gap-2">
          <GameTimer
            state={game && state}
            colour={colour}
            onTimeUp={confirmGameEnd}
          />
          {/* Keeps its height after the game ends, so the board doesn't move. */}
          <div className="flex min-h-12 flex-wrap items-center justify-between gap-2 rounded-[4px] border p-3">
            {/* While waiting, the invite panel above is the page heading. Shown
                only once the game has loaded, as "your move" needs the colour. */}
            {game && optimisticState && optimisticState.status !== "waiting" ? (
              <GameStatusBar
                status={optimisticState.status}
                turn={turn}
                colour={colour}
                inCheck={inCheck}
                result={optimisticState.result}
                winner={optimisticState.winner}
              />
            ) : (
              <div />
            )}
            <div
              role="toolbar"
              aria-label="Game actions"
              className="ml-auto hidden flex-wrap items-center justify-end gap-3 min-[550px]:flex"
            >
              {(!optimisticState || canResign) && (
                <ResignButton onResign={resign} />
              )}
              <DrawControls
                canOffer={!optimisticState || canOfferDraw}
                canWithdraw={canWithdrawDraw}
                canRespond={canRespondToDraw}
                wasDeclined={drawWasDeclined}
                onOffer={offerDraw}
                onWithdraw={withdrawDraw}
                onAccept={acceptDraw}
                onReject={rejectDraw}
              />
            </div>
            <GameMenu
              canResign={!optimisticState || canResign}
              canOffer={!optimisticState || canOfferDraw}
              canWithdraw={canWithdrawDraw}
              canRespond={canRespondToDraw}
              onResign={resign}
              onOffer={offerDraw}
              onWithdraw={withdrawDraw}
              onAccept={acceptDraw}
              onReject={rejectDraw}
            />
          </div>
        </div>
        <div className="relative aspect-square w-full">
          <ChessBoard
            title={`You are playing ${colour}`}
            gameState={optimisticState?.gameState ?? emptyBoard}
            orientation={colour}
            boardIsActiveForPlayer={canMove ?? false}
            showNotation={game !== undefined}
            onMove={play}
          />
          {!optimisticState && (
            <div
              role="status"
              className="absolute inset-0 flex flex-col items-center justify-center gap-2 bg-background/40"
            >
              <LoaderCircle
                aria-hidden
                className="size-10 animate-spin text-foreground"
              />
              <span className="text-sm font-semibold">Loading game</span>
            </div>
          )}
        </div>
      </div>
      {/* Fixed over the whole page, so it doesn't need to sit inside the board. */}
      {optimisticState?.status === "completed" && (
        <GameOverMenu
          result={optimisticState.result}
          winner={optimisticState.winner}
          colour={colour}
        />
      )}
      {(connectionStatus === "reconnecting" ||
        connectionStatus === "disconnected") && (
        <ConnectionMenu status={connectionStatus} />
      )}
    </>
  );
}
