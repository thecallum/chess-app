import { useCallback, useEffect, useRef, useState } from "react";
import type { MoveIntent } from "../components/chess-board";
import {
  createGameConnection,
  type ConnectionStatus,
  type GameConnection,
  type GameStateMessage,
} from "../lib/game-connection";

export type MoveResult = { ok: true } | { ok: false; error: string };

export type GameSession = ReturnType<typeof useGameSession>;

export function useGameSession(gameId: string) {
  const [state, setState] = useState<GameStateMessage>();
  const [connectionStatus, setConnectionStatus] =
    useState<ConnectionStatus>("connecting");
  const connectionRef = useRef<GameConnection>(null);

  useEffect(() => {
    // Ignores events from a connection this effect has already stopped.
    let active = true;
    const setStatus = (status: ConnectionStatus) => {
      if (active) setConnectionStatus(status);
    };

    const connection = createGameConnection(gameId);
    connectionRef.current = connection;

    connection.onGameState((next) => {
      if (active) setState(next);
    });
    connection.onStatusChange(setStatus);

    connection.start().then(
      () => setStatus("connected"),
      (error) => {
        console.error(error);
        setStatus("disconnected");
      },
    );

    return () => {
      active = false;
      connectionRef.current = null;
      void connection.stop();
    };
  }, [gameId]);

  async function move(intent: MoveIntent): Promise<MoveResult> {
    const connection = connectionRef.current;
    if (!state || !connection) return { ok: false, error: "not_connected" };

    try {
      await connection.sendMove(state.currentMove, intent);
      return { ok: true };
    } catch (error) {
      return { ok: false, error: (error as Error).message };
    }
  }

  async function send(
    action: (connection: GameConnection) => Promise<void>,
  ): Promise<MoveResult> {
    const connection = connectionRef.current;
    if (!connection) return { ok: false, error: "not_connected" };

    try {
      await action(connection);
      return { ok: true };
    } catch (error) {
      return { ok: false, error: (error as Error).message };
    }
  }

  const resign = () => send((c) => c.resign());
  const abortGame = () => send((c) => c.abortGame());
  const offerDraw = () => send((c) => c.offerDraw());
  const acceptDraw = () => send((c) => c.acceptDraw());
  const rejectDraw = () => send((c) => c.rejectDraw());
  const withdrawDraw = () => send((c) => c.withdrawDraw());

  // A clock has hit zero. If the server agrees, it sends both players the result.
  // Stable, so the timer's effect only runs when time runs out.
  const confirmGameEnd = useCallback(() => {
    connectionRef.current?.confirmGameEnd().catch(console.error);
  }, []);

  return {
    state,
    connectionStatus,
    move,
    resign,
    abortGame,
    offerDraw,
    acceptDraw,
    rejectDraw,
    withdrawDraw,
    confirmGameEnd,
  };
}
