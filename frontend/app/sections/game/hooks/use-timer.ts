import { useEffect, useState } from "react";
import { playerTimerIsRunning, timeLeftInMs } from "../lib/clocks";
import type { GameStateMessage } from "../lib/game-connection";

function useTimerInterval(timerIsRunning: boolean) {
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    if (!timerIsRunning) return;

    // When rendering the time left from state, it can look out of sync depending on the devices clock.
    // We run this every 200ms to ensure time left appears in sync

    const timer = setInterval(() => setNow(Date.now()), 200);
    return () => clearInterval(timer);
  }, [timerIsRunning]);

  return now;
}

const TIME_UP_RETRY_MS = 2_000;

export function useTimer(
  state: GameStateMessage | undefined,
  onTimeUp: () => void,
) {
  const whiteTimerIsRunning = playerTimerIsRunning(state, "white");
  const blackTimerIsRunning = playerTimerIsRunning(state, "black");

  const now = useTimerInterval(whiteTimerIsRunning || blackTimerIsRunning);

  const white = {
    ms: timeLeftInMs(state, "white", now, whiteTimerIsRunning),
    running: whiteTimerIsRunning,
  };
  const black = {
    ms: timeLeftInMs(state, "black", now, blackTimerIsRunning),
    running: blackTimerIsRunning,
  };

  const timeIsUp =
    (white.running && white.ms === 0) || (black.running && black.ms === 0);

  // Trigger timeup event
  // Asks the server to end the game, then asks again every few seconds until it
  // does. The device clock can be slightly ahead of the server's, so the first
  // ask may come too early. Stops once the game ends and the clock stops running.
  useEffect(() => {
    if (!timeIsUp) return;

    onTimeUp();
    const retry = setInterval(onTimeUp, TIME_UP_RETRY_MS);
    return () => clearInterval(retry);
  }, [timeIsUp, onTimeUp]);

  return { white, black };
}
