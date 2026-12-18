import type { GameSummary } from "~/lib/api";

// What the banner says about the player's unfinished games.
export function describeActiveGames(games: GameSummary[]) {
  if (games.length === 0) return undefined;

  if (games.length > 1) {
    return {
      text: `You have ${games.length} games in progress`,
      href: "/play/games",
    };
  }

  const [game] = games;
  const text =
    game.status === "waiting"
      ? "Your game is waiting for an opponent"
      : game.isMyTurn
        ? "Your game is in progress · your move"
        : "Your game is in progress · opponent's move";
  return { text, href: "/play/games" };
}
