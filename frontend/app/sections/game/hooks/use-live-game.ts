import { Chess } from "chess.js";
import { startTransition, useOptimistic } from "react";
import type { Colour, Game } from "~/lib/api";
import type { MoveIntent } from "../components/chess-board";
import type { GameSession } from "./use-game-session";

const applyMove = (gameState: string, intent: MoveIntent) => {
  const game = new Chess(gameState);
  game.move(intent);
  return game.fen();
};

// The session is started by the caller, so it can connect before the game loads.
export function useLiveGame(game: Game, session: GameSession) {
  const {
    connectionStatus,
    move,
    resign,
    offerDraw,
    acceptDraw,
    rejectDraw,
    withdrawDraw,
    confirmGameEnd,
  } = session;

  // The hub's state once it arrives, the state from loading the game until then.
  const state = session.state ?? game.state;

  const [optimisticState, showMove] = useOptimistic(
    state,
    (current, gameState: string) => current && { ...current, gameState },
  );

  const position = new Chess(optimisticState?.gameState);
  const turn: Colour = position.turn() === "w" ? "white" : "black";
  const canMove =
    turn === game.colour && optimisticState?.status === "in_progress";

  const isInProgress = optimisticState?.status === "in_progress";
  const drawOffer = optimisticState?.drawOffer;
  const offerPending = drawOffer?.status === "offered";
  const offeredByMe = offerPending && drawOffer.offeredBy === game.colour;

  function play(intent: MoveIntent) {
    if (!state) return;

    // Wraps within an optimistic transition
    // so move shows before server replies
    startTransition(async () => {
      showMove(applyMove(state.gameState, intent));
      await move(intent);
    });
  }

  return {
    state,
    optimisticState,
    connectionStatus,
    turn,
    inCheck: position.inCheck(),
    canMove,
    canResign: isInProgress,
    canOfferDraw: isInProgress && !offerPending,
    canWithdrawDraw: isInProgress && offeredByMe,
    canRespondToDraw: isInProgress && offerPending && !offeredByMe,
    drawWasDeclined:
      isInProgress &&
      drawOffer?.status === "rejected" &&
      drawOffer.offeredBy === game.colour,
    play,
    resign,
    offerDraw,
    acceptDraw,
    rejectDraw,
    withdrawDraw,
    confirmGameEnd,
  };
}
