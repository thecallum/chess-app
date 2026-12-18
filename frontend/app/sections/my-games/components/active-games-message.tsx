import { ChevronRight } from "lucide-react";
import { Link } from "react-router";
import { useMyGames } from "../hooks/use-my-games";

// "You have 2 games in progress", styled like the banner. Links to the games page.
export function ActiveGamesMessage() {
  const { data: games } = useMyGames();
  const count = games?.length ?? 0;

  if (count === 0) return null;

  return (
    <div role="status">
      <Link
        to="/play/games"
        className="flex min-h-11 items-center justify-between gap-3 rounded-xl bg-accent-1 px-4 py-2 text-sm font-medium text-primary"
      >
        <span>
          You have {count} {count === 1 ? "game" : "games"} in progress
        </span>
        <span className="inline-flex shrink-0 items-center gap-1 font-semibold">
          Resume
          <ChevronRight aria-hidden className="size-4" />
        </span>
      </Link>
    </div>
  );
}
