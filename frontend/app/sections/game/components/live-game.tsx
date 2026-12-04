import type { Game } from "~/lib/api";
import { ChessBoard } from "./chess-board";
import { ConnectionMenu } from "./connection-menu";
import { DrawControls } from "./draw-controls";
import { GameGrid } from "./game-grid";
import { GameOverMenu } from "./game-over-menu";
import { GameStatusBar } from "./game-status-bar";
import { GameTimer } from "./game-timer";
import { ResignButton } from "./resign-button";
import { WaitingForOpponent } from "./waiting-for-opponent";
import type { GameSession } from "../hooks/use-game-session";
import { useLiveGame } from "../hooks/use-live-game";

// The game being played, driven by useLiveGame.
export function LiveGame({
  game,
  session,
}: {
  game: Game;
  session: GameSession;
}) {
  const { colour } = game;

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
    offerDraw,
    acceptDraw,
    rejectDraw,
    withdrawDraw,
  } = useLiveGame(game, session);

  return (
    <>
      {optimisticState.status === "waiting" && (
        <WaitingForOpponent game={game} />
      )}
      <GameGrid>
        {/* While waiting, the invite panel above is the page heading. */}
        {optimisticState.status !== "waiting" ? (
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
        <div className="flex flex-col gap-2">
          <GameTimer state={state} colour={colour} onTimeUp={confirmGameEnd} />
          {/* Keeps its height after the game ends, so the board doesn't move. */}
          <div
            role="toolbar"
            aria-label="Game actions"
            className="flex min-h-12 flex-wrap items-center justify-between gap-2"
          >
            {canResign && <ResignButton onResign={resign} />}
            <DrawControls
              canOffer={canOfferDraw}
              canWithdraw={canWithdrawDraw}
              canRespond={canRespondToDraw}
              wasDeclined={drawWasDeclined}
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
            gameState={optimisticState.gameState}
            orientation={colour}
            boardIsActiveForPlayer={canMove}
            onMove={play}
          />
        </div>
      </GameGrid>
      {/* Fixed over the whole page, so it doesn't need to sit inside the board. */}
      {optimisticState.status === "completed" && (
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
