import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { GameSummary } from "~/lib/api";
import { useMyGames } from "../hooks/use-my-games";
import { MyGamesList } from "./my-games-list";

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

function renderList(query: Partial<MyGames>) {
  vi.mocked(useMyGames).mockReturnValue(query as MyGames);

  return render(
    <MemoryRouter>
      <MyGamesList />
    </MemoryRouter>,
  );
}

describe("MyGamesList", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("shows a loading message while the games load", () => {
    // Act
    renderList({ isPending: true, isError: false, data: undefined });

    // Assert
    expect(screen.getByText("Loading…")).toBeInTheDocument();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });

  it("shows an error message when the games can't be loaded", () => {
    // Act
    renderList({ isPending: false, isError: true, data: undefined });

    // Assert
    expect(screen.getByText("Couldn't load your games.")).toBeInTheDocument();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });

  it("shows a message when there are no games", () => {
    // Act
    renderList({ isPending: false, isError: false, data: [] });

    // Assert
    expect(
      screen.getByText("You have no games in progress."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });

  it("renders a link to each game", () => {
    // Arrange
    const games = [game("g1"), game("g2"), game("g3")];

    // Act
    renderList({ isPending: false, isError: false, data: games });

    // Assert
    const links = screen.getAllByRole("link");
    expect(links.map((link) => link.getAttribute("href"))).toEqual([
      "/play/games/g1",
      "/play/games/g2",
      "/play/games/g3",
    ]);
  });
});
