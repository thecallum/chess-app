import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { useActiveGamesNotice } from "../hooks/use-active-games-notice";
import { ActiveGamesBanner } from "./active-games-banner";

vi.mock("../hooks/use-active-games-notice");

function renderBanner() {
  return render(
    <MemoryRouter>
      <ActiveGamesBanner />
    </MemoryRouter>,
  );
}

describe("ActiveGamesBanner", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("renders nothing when there are no active games", () => {
    // Arrange
    vi.mocked(useActiveGamesNotice).mockReturnValue(undefined);

    // Act
    const { container } = renderBanner();

    // Assert
    expect(container).toBeEmptyDOMElement();
  });

  it("shows the notice text as a link to where the notice points", () => {
    // Arrange
    vi.mocked(useActiveGamesNotice).mockReturnValue({
      text: "Your game is in progress · your move",
      href: "/play/games",
    });

    // Act
    renderBanner();

    // Assert
    const link = screen.getByRole("link", {
      name: /your game is in progress · your move/i,
    });
    expect(link).toHaveAttribute("href", "/play/games");
    expect(screen.getByText("Resume")).toBeInTheDocument();
  });
});
