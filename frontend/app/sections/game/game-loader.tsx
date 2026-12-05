import { useParams } from "react-router";
import { GameNotFound } from "./components/game-not-found";
import { LiveGame } from "./components/live-game";
import { useGameQuery } from "./hooks/use-game-query";
import { useGameSession } from "./hooks/use-game-session";

// The game page's content: loads the game named in the URL and shows it.
// The HTTP load and the live connection start together.
export function GameLoader() {
  const { gameId } = useParams();
  const { data: game, isError } = useGameQuery(gameId);
  // Connects while the game is still loading over HTTP, so the two overlap.
  const session = useGameSession(gameId!);

  if (isError) return <GameNotFound />;

  return <LiveGame game={game} session={session} />;
}
