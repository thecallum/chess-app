import { useMyGames } from "../hooks/use-my-games";
import { GameLink } from "./game-link";

// The player's unfinished games.
export function MyGamesList() {
  const { data: games, isPending, isError } = useMyGames();

  if (isPending) return <p className="text-muted-foreground">Loading…</p>;
  if (isError) {
    return <p className="text-muted-foreground">Couldn't load your games.</p>;
  }

  if (games.length === 0) {
    return (
      <p className="text-muted-foreground">You have no games in progress.</p>
    );
  }

  return (
    <ul className="flex flex-col gap-2">
      {games.map((game) => (
        <li key={game.gameId}>
          <GameLink game={game} />
        </li>
      ))}
    </ul>
  );
}
