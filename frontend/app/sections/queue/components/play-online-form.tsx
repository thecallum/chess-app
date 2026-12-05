import { LoaderCircle } from "lucide-react";
import { useEffect, useState } from "react";
import { Button } from "~/components/ui/button";
import { useHydrated } from "~/hooks/use-hydrated";
import { useQueueSession } from "../hooks/use-queue-session";

const buttonClassName =
  "h-12 w-full text-base font-semibold sm:h-11 sm:w-auto sm:px-8";

function formatElapsed(totalSeconds: number) {
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${minutes}:${String(seconds).padStart(2, "0")}`;
}

// Counts up from when it appears, which is when the player joined the queue.
function WaitTimer() {
  const [seconds, setSeconds] = useState(0);

  useEffect(() => {
    const startedAt = Date.now();
    const interval = setInterval(
      () => setSeconds(Math.floor((Date.now() - startedAt) / 1000)),
      1000,
    );
    return () => clearInterval(interval);
  }, []);

  return (
    <p
      role="timer"
      aria-label="Time in queue"
      className="text-4xl font-semibold tabular-nums"
    >
      {formatElapsed(seconds)}
    </p>
  );
}

function describeWaiting(playersWaiting: number | undefined) {
  if (playersWaiting === undefined) return "";
  if (playersWaiting === 1) return "1 player waiting";
  return `${playersWaiting} players waiting`;
}

export function PlayOnlineForm() {
  const hydrated = useHydrated();
  const { status, playersWaiting, error, join, leave, reconnect } =
    useQueueSession();

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <span className="text-sm font-medium text-muted-foreground uppercase">
          Time control
        </span>
        <span>10 minutes each</span>
      </div>

      <div className="flex flex-col items-center gap-5 rounded-xl bg-primary p-6 text-center text-primary-foreground sm:p-8">
        {(status === "connecting" || status === "searching") && (
          <LoaderCircle
            aria-hidden
            className="my-4 size-16 animate-spin text-primary-foreground/80"
          />
        )}

        {status === "searching" && <WaitTimer />}

        <p role="status" className="min-h-6 font-medium">
          {status === "connecting" && "Connecting…"}
          {status === "idle" && describeWaiting(playersWaiting)}
          {status === "searching" &&
            `Looking for an opponent… ${describeWaiting(playersWaiting)}`}
          {status === "disconnected" &&
            "Connection lost. You've left the queue."}
        </p>

        {status === "disconnected" ? (
          <Button
            type="button"
            variant="secondary"
            onClick={reconnect}
            className={buttonClassName}
          >
            Reconnect
          </Button>
        ) : status === "searching" ? (
          <Button
            type="button"
            variant="secondary"
            onClick={() => void leave()}
            className={buttonClassName}
          >
            Leave queue
          </Button>
        ) : (
          <Button
            type="button"
            variant="secondary"
            disabled={!hydrated || status !== "idle"}
            onClick={() => void join()}
            className={buttonClassName}
          >
            Join queue
          </Button>
        )}

        {error && (
          <p role="alert" className="text-sm font-medium">
            {error}
          </p>
        )}
      </div>
    </div>
  );
}
