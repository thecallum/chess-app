import { describe, expect, it } from "vitest";
import type { GameSummary } from "~/lib/api";
import { describeActiveGames } from "./my-games-text";

let nextId = 0;

function game(overrides: Partial<GameSummary> = {}): GameSummary {
  return {
    gameId: `g${nextId++}`,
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

describe("describeActiveGames", () => {
  it("returns nothing when there are no games", () => {
    // Act
    const notice = describeActiveGames([]);

    // Assert
    expect(notice).toBeUndefined();
  });

  it("says the game is waiting for an opponent", () => {
    // Arrange
    const games = [game({ status: "waiting", isMyTurn: false })];

    // Act
    const notice = describeActiveGames(games);

    // Assert
    expect(notice).toEqual({
      text: "Your game is waiting for an opponent",
      href: "/play/games",
    });
  });

  it("says it's your move when one game is in progress on your turn", () => {
    // Arrange
    const games = [game({ status: "in_progress", isMyTurn: true })];

    // Act
    const notice = describeActiveGames(games);

    // Assert
    expect(notice).toEqual({
      text: "Your game is in progress · your move",
      href: "/play/games",
    });
  });

  it("says it's the opponent's move when one game is in progress on their turn", () => {
    // Arrange
    const games = [game({ status: "in_progress", isMyTurn: false })];

    // Act
    const notice = describeActiveGames(games);

    // Assert
    expect(notice).toEqual({
      text: "Your game is in progress · opponent's move",
      href: "/play/games",
    });
  });

  it("counts the games when there is more than one", () => {
    // Arrange
    const games = [
      game({ status: "in_progress" }),
      game({ status: "waiting", isMyTurn: false }),
      game({ status: "in_progress", isMyTurn: false }),
    ];

    // Act
    const notice = describeActiveGames(games);

    // Assert
    expect(notice).toEqual({
      text: "You have 3 games in progress",
      href: "/play/games",
    });
  });
});
