import { beforeEach, describe, expect, it, vi } from "vitest";
import { request, type GameSummary } from "~/lib/api";
import { getMyGamesRequest } from "./get-my-games-request";

vi.mock("~/lib/api");

describe("getMyGamesRequest", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("gets the player's games from /games and returns them", async () => {
    // Arrange
    const games: GameSummary[] = [
      {
        gameId: "g1",
        colour: "white",
        status: "in_progress",
        result: null,
        winner: null,
        isMyTurn: true,
        createdAt: "2026-12-18T10:00:00Z",
        completedAt: null,
      },
    ];
    vi.mocked(request).mockResolvedValue(games);

    // Act
    const result = await getMyGamesRequest();

    // Assert
    expect(request).toHaveBeenCalledWith("/games");
    expect(result).toBe(games);
  });
});
