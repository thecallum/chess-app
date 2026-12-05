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
      <div className="grid grid-cols-2 gap-2">
        <PlayerClock
          label="White"
          shortLabel={colour === "white" ? "You" : "Opponent"}
          running={false}
        />
        <PlayerClock
          label="Black"
          shortLabel={colour === "black" ? "You" : "Opponent"}
          running={false}
        />
      </div>
    );
  }

  return (
    <div className="grid grid-cols-2 gap-2">
      <PlayerClock
        label={`White (${colour === "white" ? "you" : "opponent"})`}
        shortLabel={colour === "white" ? "You" : "Opponent"}
        ms={timer.white.ms}
        running={timer.white.running}
      />
      <PlayerClock
        label={`Black (${colour === "black" ? "you" : "opponent"})`}
        shortLabel={colour === "black" ? "You" : "Opponent"}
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
  shortLabel,
  ms,
  running,
}: {
  label: string;
  shortLabel: string;
  ms?: number;
  running: boolean;
}) {
  return (
    <div
      className={`flex h-12 flex-col justify-center rounded-[4px] border px-3 min-[550px]:flex-row min-[550px]:items-center min-[550px]:justify-between ${running ? "bg-primary text-primary-foreground" : "bg-muted"}`}
    >
      <p
        className="order-1 font-mono text-xl leading-6 tabular-nums min-[550px]:order-2 min-[550px]:text-2xl min-[550px]:leading-8"
        aria-live="off"
      >
        {ms === undefined ? "-:--" : formatTime(ms)}
      </p>
      <p className="order-2 text-xs font-semibold leading-4 min-[550px]:hidden">
        {shortLabel}
      </p>
      <p className="hidden text-sm font-semibold min-[550px]:order-1 min-[550px]:block">
        {label}
      </p>
    </div>
  );
}
