import { useQuery } from "@tanstack/react-query";
import { getMyGamesRequest } from "../requests/get-my-games-request";

// The player's games, active ones first. Refetched whenever a component using it mounts,
// so the list is right after coming back from a game.
export const useMyGames = () =>
  useQuery({
    queryKey: ["my-games"],
    queryFn: getMyGamesRequest,
    // The list is a convenience, so a failure just hides it.
    retry: false,
  });
