import type { Colour } from "~/lib/api";
import type { GameStateMessage } from "../lib/game-connection";
import { useTimer } from "../hooks/use-timer";
import { formatTime } from "../lib/clocks";

export function GameTimer({
  state,
  colour,
  onTimeUp,
}: {
  state: GameStateMessage | undefined;
  colour: Colour;
  onTimeUp: () => void;
}) {
  const timer = useTimer(state, onTimeUp);

  // Before GameState arrives, the clocks show with no time.
  if (!state) {
    return (
      <div className="grid gap-2 min-[550px]:grid-cols-2">
        <PlayerClock label="White" running={false} />
        <PlayerClock label="Black" running={false} />
      </div>
    );
  }

  return (
    <div className="grid gap-2 min-[550px]:grid-cols-2">
      <PlayerClock
        label={`White (${colour === "white" ? "you" : "opponent"})`}
        ms={timer.white.ms}
        running={timer.white.running}
      />
      <PlayerClock
        label={`Black (${colour === "black" ? "you" : "opponent"})`}
        ms={timer.black.ms}
        running={timer.black.running}
      />
    </div>
  );
}

// One player's clock, shown as a bar above or below the board. Only shows the
// time; GameTimer counts it down. Times are in milliseconds.
function PlayerClock({
  label,
  ms,
  running,
}: {
  label: string;
  ms?: number;
  running: boolean;
}) {
  return (
    <div
      className={`flex h-12 items-center justify-between rounded-[4px] border px-3 ${running ? "bg-primary text-primary-foreground" : "bg-muted"}`}
    >
      <p className="text-sm font-semibold">{label}</p>
      <p className="font-mono text-2xl tabular-nums" aria-live="off">
        {ms === undefined ? "-:--" : formatTime(ms)}
      </p>
    </div>
  );
}
