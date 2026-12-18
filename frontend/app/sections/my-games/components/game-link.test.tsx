import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Colour, GameSummary } from "~/lib/api";
import { headingText } from "~/sections/game/lib/game-text";
import { GameLink } from "./game-link";

vi.mock("~/sections/game/lib/game-text");

function game(overrides: Partial<GameSummary> = {}): GameSummary {
  return {
    gameId: "g1",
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

function renderLink(summary: GameSummary) {
  render(
    <MemoryRouter>
      <GameLink game={summary} />
    </MemoryRouter>,
  );
}

describe("GameLink", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.mocked(headingText).mockReturnValue("Your move");
  });

  it("shows the heading text for the game's status and turn", () => {
    // Act
    renderLink(game({ status: "waiting", isMyTurn: false }));

    // Assert
    expect(headingText).toHaveBeenCalledWith("waiting", false);
    expect(screen.getByText("Your move")).toBeInTheDocument();
  });

  it.each<Colour>(["white", "black"])(
    "shows that you are playing %s",
    (colour) => {
      // Act
      renderLink(game({ colour }));

      // Assert
      expect(screen.getByText(`You are playing ${colour}`)).toBeInTheDocument();
    },
  );

  it("links to the game's page", () => {
    // Act
    renderLink(game({ gameId: "abc-123" }));

    // Assert
    expect(screen.getByRole("link")).toHaveAttribute(
      "href",
      "/play/games/abc-123",
    );
  });
});
