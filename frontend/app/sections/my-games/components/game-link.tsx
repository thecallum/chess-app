import { ChevronRight } from "lucide-react";
import { Link } from "react-router";
import type { GameSummary } from "~/lib/api";
import { headingText } from "~/sections/game/lib/game-text";

export function GameLink({ game }: { game: GameSummary }) {
  return (
    <Link
      to={`/play/games/${game.gameId}`}
      className="group flex min-h-16 items-center justify-between gap-3 rounded-xl bg-primary p-4 text-primary-foreground outline-none transition hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-accent-1/50"
    >
      <span className="flex flex-col gap-0.5">
        <span className="font-semibold">
          {headingText(game.status, game.isMyTurn)}
        </span>
        <span className="text-sm opacity-70">
          You are playing {game.colour}
        </span>
      </span>
      <ChevronRight
        aria-hidden
        className="size-5 shrink-0 opacity-60 transition-transform group-hover:translate-x-0.5"
      />
    </Link>
  );
}
