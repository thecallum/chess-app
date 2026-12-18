import { ChevronRight } from "lucide-react";
import { Link } from "react-router";
import { useActiveGamesNotice } from "../hooks/use-active-games-notice";

// A strip under the navbar while the player has an unfinished game.
export function ActiveGamesBanner() {
  const notice = useActiveGamesNotice();

  if (!notice) return null;

  return (
    <div role="status" className="bg-accent-1 text-primary">
      <Link
        to={notice.href}
        className="mx-auto flex min-h-11 max-w-3xl items-center justify-between gap-3 px-4 py-2 text-sm font-medium outline-none focus-visible:underline sm:px-6"
      >
        <span>{notice.text}</span>
        <span className="inline-flex shrink-0 items-center gap-1 font-semibold">
          Resume
          <ChevronRight aria-hidden className="size-4" />
        </span>
      </Link>
    </div>
  );
}
