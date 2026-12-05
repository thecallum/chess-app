import { render, screen } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { GameLoader } from "./game-loader";
import { useGameQuery } from "./hooks/use-game-query";
import { useGameSession } from "./hooks/use-game-session";

// The section only reads these fields from the query result.
const mockQuery = (result: Partial<ReturnType<typeof useGameQuery>>) =>
  vi
    .mocked(useGameQuery)
    .mockReturnValue(result as ReturnType<typeof useGameQuery>);

vi.mock("./hooks/use-game-query");
vi.mock("./hooks/use-game-session");
// The board talks to the game hub, which isn't what's under test here.
vi.mock("./components/live-game", () => ({
  LiveGame: () => <p>Board</p>,
}));

function renderSection() {
  render(
    <MemoryRouter initialEntries={["/play/games/g1"]}>
      <Routes>
        <Route path="/play/games/:gameId" element={<GameLoader />} />
      </Routes>
    </MemoryRouter>,
  );
}

describe("GameLoader", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("loads the game named in the URL", () => {
    // Arrange
    mockQuery({ isError: false });

    // Act
    renderSection();

    // Assert
    expect(useGameQuery).toHaveBeenCalledWith("g1");
  });

  it("starts the game session for the game named in the URL", () => {
    // Arrange
    mockQuery({ isError: false });

    // Act
    renderSection();

    // Assert
    expect(useGameSession).toHaveBeenCalledWith("g1");
  });

  it("shows the game before the game or the session has loaded", () => {
    // Arrange
    mockQuery({ isError: false, data: undefined });

    // Act
    renderSection();

    // Assert
    expect(screen.getByText("Board")).toBeInTheDocument();
  });

  it("shows the not found page with a link to set up a game when the game can't be loaded", () => {
    // Arrange
    mockQuery({ isError: true });

    // Act
    renderSection();

    // Assert
    expect(
      screen.getByRole("heading", { name: /game not found/i }),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /start a game/i })).toHaveAttribute(
      "href",
      "/play/setup",
    );
    expect(screen.queryByText("Board")).not.toBeInTheDocument();
  });
});
