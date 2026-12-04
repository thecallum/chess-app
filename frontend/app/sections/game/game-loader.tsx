import { useParams } from "react-router";
import { LiveGame } from "./components/live-game";
import { GameSkeleton } from "./components/game-skeleton";
import { GameNotFound } from "./components/game-not-found";
import { useGameSession } from "./hooks/use-game-session";
import { useGameQuery } from "./hooks/use-game-query";

// The game page's content: loads the game named in the URL and shows it.
// The HTTP load and the live connection start together.
export function GameLoader() {
  const { gameId } = useParams();
  const { data: game, isPending, isError } = useGameQuery(gameId);
  // Connects while the game is still loading over HTTP, so the two overlap.
  const session = useGameSession(gameId!);

  if (isPending) {
    return <GameSkeleton />;
  }
  if (isError) return <GameNotFound />;

  return <LiveGame game={game} session={session} />;
}
