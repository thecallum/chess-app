import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { renderHook, waitFor } from "@testing-library/react";
import { createElement, type ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { GameSummary } from "~/lib/api";
import { getMyGamesRequest } from "../requests/get-my-games-request";
import { useMyGames } from "./use-my-games";

vi.mock("../requests/get-my-games-request");

function renderQuery() {
  const client = new QueryClient();
  const wrapper = ({ children }: { children: ReactNode }) =>
    createElement(QueryClientProvider, { client }, children);
  return renderHook(() => useMyGames(), { wrapper });
}

describe("useMyGames", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("returns the player's games", async () => {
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
    vi.mocked(getMyGamesRequest).mockResolvedValue(games);

    // Act
    const { result } = renderQuery();

    // Assert
    await waitFor(() => expect(result.current.data).toBe(games));
    expect(getMyGamesRequest).toHaveBeenCalledOnce();
  });

  it("doesn't retry when the request fails", async () => {
    // Arrange
    vi.mocked(getMyGamesRequest).mockRejectedValue(new Error("failed"));

    // Act
    const { result } = renderQuery();

    // Assert
    await waitFor(() => expect(result.current.isError).toBe(true));
    expect(getMyGamesRequest).toHaveBeenCalledOnce();
  });
});
