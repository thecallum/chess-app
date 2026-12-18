import { useMatch } from "react-router";
import { ActiveGamesBanner } from "./active-games-banner";

// The banner, everywhere except on a game page, where it'd point at the page you're on.
// Not mounting it there also skips its request, and it refetches when you leave the game.
export function ActiveGamesNotices() {
  const onGamePage = useMatch("/play/games/:gameId");

  if (onGamePage) return null;

  return <ActiveGamesBanner />;
}
