import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { GameSummary } from "~/lib/api";
import { useMyGames } from "../hooks/use-my-games";
import { ActiveGamesMessage } from "./active-games-message";

vi.mock("../hooks/use-my-games");

type MyGames = ReturnType<typeof useMyGames>;

function game(id: string): GameSummary {
  return {
    gameId: id,
    colour: "white",
    status: "in_progress",
    result: null,
    winner: null,
    isMyTurn: true,
    createdAt: "2026-12-18T10:00:00Z",
    completedAt: null,
  };
}

function gamesList(count: number) {
  return Array.from({ length: count }, (_, i) => game(`g${i}`));
}

function renderMessage(games: GameSummary[] | undefined) {
  vi.mocked(useMyGames).mockReturnValue({ data: games } as MyGames);

  return render(
    <MemoryRouter>
      <ActiveGamesMessage />
    </MemoryRouter>,
  );
}

describe("ActiveGamesMessage", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("renders nothing when there are no games", () => {
    // Act
    const { container } = renderMessage([]);

    // Assert
    expect(container).toBeEmptyDOMElement();
  });

  it("renders nothing while the games are still loading", () => {
    // Act
    const { container } = renderMessage(undefined);

    // Assert
    expect(container).toBeEmptyDOMElement();
  });

  it("shows a link to the games page when there are active games", () => {
    // Act
    renderMessage(gamesList(1));

    // Assert
    const link = screen.getByRole("link", { name: /game in progress/i });
    expect(link).toHaveAttribute("href", "/play/games");
    expect(screen.getByText("Resume")).toBeInTheDocument();
  });

  it.each([
    [1, "You have 1 game in progress"],
    [2, "You have 2 games in progress"],
    [5, "You have 5 games in progress"],
  ])("with %s games, says %s", (count, expected) => {
    // Act
    renderMessage(gamesList(count));

    // Assert
    expect(screen.getByText(expected)).toBeInTheDocument();
  });
});
