import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router";
import { ensureSession } from "~/lib/api";
import {
  createQueueConnection,
  type QueueConnection,
} from "../lib/queue-connection";

export type QueueStatus = "connecting" | "idle" | "searching" | "disconnected";

const joinErrors: Record<string, string> = {
  already_queued: "You're already searching in another tab.",
  already_in_game:
    "You're already in a game. Finish it before searching for a new one.",
};

export function useQueueSession() {
  const navigate = useNavigate();
  const [status, setStatus] = useState<QueueStatus>("connecting");
  const [playersWaiting, setPlayersWaiting] = useState<number>();
  const [error, setError] = useState<string>();
  // Changing this starts a new connection.
  const [attempt, setAttempt] = useState(0);
  const connectionRef = useRef<QueueConnection>(null);

  useEffect(() => {
    // Ignores events from a connection this effect has already stopped.
    let active = true;

    const connection = createQueueConnection();
    connectionRef.current = connection;

    connection.onQueueUpdated((message) => {
      if (active) setPlayersWaiting(message.playersWaiting);
    });
    connection.onMatchFound((message) => {
      if (active) void navigate(`/play/games/${message.gameId}`);
    });
    connection.onClose(() => {
      if (active) setStatus("disconnected");
    });

    // The hub needs the guest cookie, which a first visit doesn't have yet.
    ensureSession()
      .then(() => connection.start())
      .then(
        () => {
          if (active) setStatus("idle");
        },
        (startError) => {
          console.error(startError);
          if (active) setStatus("disconnected");
        },
      );

    return () => {
      active = false;
      connectionRef.current = null;
      void connection.stop();
    };
  }, [attempt, navigate]);

  async function join() {
    setError(undefined);
    try {
      await connectionRef.current?.joinQueue();
      setStatus("searching");
    } catch (joinError) {
      const message = (joinError as Error).message;
      setError(
        Object.entries(joinErrors).find(([code]) =>
          message.includes(code),
        )?.[1] ?? "Couldn't join the queue. Please try again.",
      );
    }
  }

  async function leave() {
    setError(undefined);
    try {
      await connectionRef.current?.leaveQueue();
      setStatus("idle");
    } catch {
      setError("Couldn't leave the queue. Please try again.");
    }
  }

  function reconnect() {
    setError(undefined);
    setStatus("connecting");
    setAttempt((current) => current + 1);
  }

  return { status, playersWaiting, error, join, leave, reconnect };
}
