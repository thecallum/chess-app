import { describeActiveGames } from "../lib/my-games-text";
import { useMyGames } from "./use-my-games";

// The text and link for the banner, or undefined when there's nothing to show.
export function useActiveGamesNotice() {
  const { data: games } = useMyGames();
  return describeActiveGames(games ?? []);
}
