import { render, screen } from "@testing-library/react";
import {
  RouterProvider,
  createMemoryRouter,
  type LoaderFunctionArgs,
} from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError, type Game } from "~/lib/api";
import { joinGameRequest } from "~/sections/setup/requests/join-game-request";
import PlayJoin, { clientLoader, meta } from "./play.join";

vi.mock("~/sections/setup/requests/join-game-request");

const game: Game = {
  gameId: "088f2076-e370-463a-ae70-5410f1f34d46",
  code: "ABC123",
  colour: "black",
  status: "in_progress",
};

function renderJoinRoute(code: string) {
  const router = createMemoryRouter(
    [
      { path: "/play/join/:code", Component: PlayJoin, loader: clientLoader },
      { path: "/play/games/:gameId", element: <p>Game page</p> },
      { path: "/play/setup/play-with-friends", element: <p>Friends page</p> },
    ],
    { initialEntries: [`/play/join/${code}`] },
  );
  render(<RouterProvider router={router} />);
  return router;
}

describe("clientLoader", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("joins with the code from the link", async () => {
    // Arrange
    vi.mocked(joinGameRequest).mockResolvedValue(game);
    const args = { params: { code: "ABC123" } } as unknown as LoaderFunctionArgs;

    // Act
    await clientLoader(args);

    // Assert
    expect(joinGameRequest).toHaveBeenCalledWith("ABC123");
  });

  it("redirects to the game when the join succeeds", async () => {
    // Arrange
    vi.mocked(joinGameRequest).mockResolvedValue(game);
    const args = { params: { code: "ABC123" } } as unknown as LoaderFunctionArgs;

    // Act
    const result = (await clientLoader(args)) as Response;

    // Assert
    expect(result.headers.get("Location")).toBe(`/play/games/${game.gameId}`);
  });

  it("returns a message instead of redirecting when the join fails", async () => {
    // Arrange
    vi.mocked(joinGameRequest).mockRejectedValue(
      new ApiError(404, "invalid_code"),
    );
    const args = { params: { code: "NOPE" } } as unknown as LoaderFunctionArgs;

    // Act
    const result = await clientLoader(args);

    // Assert
    expect(result).toEqual({ error: "That invite code doesn't exist." });
  });
});

describe("PlayJoin", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("sends the player to the game when the link works", async () => {
    // Arrange
    vi.mocked(joinGameRequest).mockResolvedValue(game);

    // Act
    const router = renderJoinRoute("ABC123");

    // Assert
    expect(await screen.findByText("Game page")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/play/games/${game.gameId}`);
  });

  it("shows why the join failed when the code is invalid", async () => {
    // Arrange
    vi.mocked(joinGameRequest).mockRejectedValue(
      new ApiError(404, "invalid_code"),
    );

    // Act
    renderJoinRoute("NOPE");

    // Assert
    expect(await screen.findByRole("alert")).toHaveTextContent(
      /that invite code doesn't exist/i,
    );
  });

  it("links back to play a friend when the join fails", async () => {
    // Arrange
    vi.mocked(joinGameRequest).mockRejectedValue(new ApiError(409, "game_full"));

    // Act
    renderJoinRoute("ABC123");

    // Assert
    expect(
      await screen.findByRole("link", { name: /play a friend/i }),
    ).toHaveAttribute("href", "/play/setup/play-with-friends");
  });
});

describe("meta", () => {
  it("provides a title", () => {
    // Act
    const tags = meta();

    // Assert
    expect(tags).toContainEqual({ title: expect.stringMatching(/\S/) });
  });
});
