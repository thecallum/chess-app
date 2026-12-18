import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { describe, expect, it, vi } from "vitest";
import { ActiveGamesNotices } from "./active-games-notices";

vi.mock("./active-games-banner", () => ({
  ActiveGamesBanner: () => <div>Banner</div>,
}));

function renderAt(path: string) {
  render(
    <MemoryRouter initialEntries={[path]}>
      <ActiveGamesNotices />
    </MemoryRouter>,
  );
}

describe("ActiveGamesNotices", () => {
  it.each([
    "/",
    "/play/setup",
    "/play/setup/play-online",
    "/play/join/ABC123",
    "/play/games",
  ])("shows the banner on %s", (path) => {
    // Act
    renderAt(path);

    // Assert
    expect(screen.getByText("Banner")).toBeInTheDocument();
  });

  it("does not show the banner on a game page", () => {
    // Act
    renderAt("/play/games/3f2a9c1e-8b7d-4e5a-9c3b-1d2e4f5a6b7c");

    // Assert
    expect(screen.queryByText("Banner")).not.toBeInTheDocument();
  });
});
