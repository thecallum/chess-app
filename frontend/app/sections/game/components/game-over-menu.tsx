import { Link } from "react-router";
import { buttonVariants } from "~/components/ui/button";
import type { Colour } from "~/lib/api";
import { outcomeText, resultText } from "../lib/game-text";
import { MenuDialog } from "./menu-dialog";

// Shown over the whole page when the game ends, centred on screen. On a phone
// the card is full width; from sm it's a small card.
export function GameOverMenu({
  result,
  winner,
  colour,
}: {
  result: string | null;
  winner: Colour | null;
  colour: Colour;
}) {
  return (
    <MenuDialog labelledBy="game-over">
      <h2 id="game-over" className="text-2xl font-semibold tracking-tight">
        Game over
      </h2>
      <p className="text-lg">{outcomeText(winner, colour)}</p>
      {result && (
        <p className="text-sm text-muted-foreground">By {resultText(result)}</p>
      )}
      <Link
        to="/play/setup"
        className={buttonVariants({ size: "lg", className: "h-12 w-full" })}
      >
        Play again
      </Link>
    </MenuDialog>
  );
}
