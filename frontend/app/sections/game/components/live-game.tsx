import type { Game } from "~/lib/api";
import { ChessBoard } from "./chess-board";
import { ConnectionMenu } from "./connection-menu";
import { DrawControls } from "./draw-controls";
import { BoardSlot, GameActions, GameGrid } from "./game-grid";
import { emptyBoard } from "./game-skeleton";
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
      {/* The status from the page load until the state arrives, so the invite
          panel shows straight away and goes when the opponent joins. */}
      {(optimisticState?.status ?? game.status) === "waiting" && (
        <WaitingForOpponent game={game} />
      )}
      <GameGrid>
        {/* While waiting, the invite panel above is the page heading. */}
        {optimisticState && optimisticState.status !== "waiting" ? (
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
          <GameActions>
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
          </GameActions>
        </div>
        <BoardSlot>
          <ChessBoard
            title={`You are playing ${colour}`}
            gameState={optimisticState?.gameState ?? emptyBoard}
            orientation={colour}
            boardIsActiveForPlayer={canMove}
            onMove={play}
          />
        </BoardSlot>
      </GameGrid>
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
