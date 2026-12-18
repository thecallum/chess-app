import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { GameSummary } from "~/lib/api";
import PlayGames from "~/routes/play.games";
import PlaySetup from "~/routes/play.setup";
import { ActiveGamesNotices } from "./components/active-games-notices";
import { getMyGamesRequest } from "./requests/get-my-games-request";

// Everything runs for real, from the page down to the query. Only the request is fake.
vi.mock("./requests/get-my-games-request");

function game(id: string, overrides: Partial<GameSummary> = {}): GameSummary {
  return {
    gameId: id,
    colour: "white",
    status: "in_progress",
    result: null,
    winner: null,
    isMyTurn: true,
    createdAt: "2026-12-18T10:00:00Z",
    completedAt: null,
    ...overrides,
  };
}

// Renders the page, then waits for the games to load and show, so the assertions that
// something is missing can't pass just because nothing has rendered yet.
async function renderPage(page: React.ReactNode, path = "/") {
  const client = new QueryClient();
  await act(async () => {
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter initialEntries={[path]}>{page}</MemoryRouter>
      </QueryClientProvider>,
    );
  });
  await waitFor(() =>
    expect(client.getQueryState(["my-games"])?.status).toBe("success"),
  );
  await act(() => new Promise((resolve) => setTimeout(resolve, 0)));
}

describe("my games", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  describe("banner", () => {
    it("shows when the player has active games", async () => {
      // Arrange
      vi.mocked(getMyGamesRequest).mockResolvedValue([game("g1")]);

      // Act
      await renderPage(<ActiveGamesNotices />);

      // Assert
      const link = screen.getByRole("link", {
        name: /your game is in progress · your move/i,
      });
      expect(link).toHaveAttribute("href", "/play/games");
    });

    it("doesn't show when the player has no active games", async () => {
      // Arrange
      vi.mocked(getMyGamesRequest).mockResolvedValue([]);

      // Act
      await renderPage(<ActiveGamesNotices />);

      // Assert
      expect(getMyGamesRequest).toHaveBeenCalled();
      expect(screen.queryByRole("status")).not.toBeInTheDocument();
      expect(screen.queryByRole("link")).not.toBeInTheDocument();
    });
  });

  describe("setup page", () => {
    it("shows how many games are in progress", async () => {
      // Arrange
      vi.mocked(getMyGamesRequest).mockResolvedValue([
        game("g1"),
        game("g2", { isMyTurn: false }),
      ]);

      // Act
      await renderPage(<PlaySetup />, "/play/setup");

      // Assert
      const link = screen.getByRole("link", {
        name: /you have 2 games in progress/i,
      });
      expect(link).toHaveAttribute("href", "/play/games");
    });

    it("doesn't show the message when the player has no active games", async () => {
      // Arrange
      vi.mocked(getMyGamesRequest).mockResolvedValue([]);

      // Act
      await renderPage(<PlaySetup />, "/play/setup");

      // Assert
      expect(getMyGamesRequest).toHaveBeenCalled();
      expect(screen.queryByText(/in progress/i)).not.toBeInTheDocument();
    });
  });

  describe("games page", () => {
    it("lists the player's games", async () => {
      // Arrange
      vi.mocked(getMyGamesRequest).mockResolvedValue([
        game("g1", { isMyTurn: true }),
        game("g2", { isMyTurn: false }),
      ]);

      // Act
      await renderPage(<PlayGames />, "/play/games");

      // Assert
      const links = screen.getAllByRole("link");
      expect(links.map((link) => link.getAttribute("href"))).toEqual([
        "/play/games/g1",
        "/play/games/g2",
      ]);
      expect(screen.getByText("Your move")).toBeInTheDocument();
      expect(screen.getByText("Opponent's move")).toBeInTheDocument();
    });

    it("says so when the player has no games", async () => {
      // Arrange
      vi.mocked(getMyGamesRequest).mockResolvedValue([]);

      // Act
      await renderPage(<PlayGames />, "/play/games");

      // Assert
      expect(
        screen.getByText("You have no games in progress."),
      ).toBeInTheDocument();
      expect(screen.queryByRole("link")).not.toBeInTheDocument();
    });
  });
});
