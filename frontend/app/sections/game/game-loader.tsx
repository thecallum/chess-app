import { useParams } from "react-router";
import { LiveGame } from "./components/live-game";
import { useGameSession } from "./hooks/use-game-session";

// The game page's content. The live connection starts here, so it overlaps with
// the HTTP load that LiveGame does.
export function GameLoader() {
  const { gameId } = useParams();
  const session = useGameSession(gameId!);

  return <LiveGame gameId={gameId} session={session} />;
}
