import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { describe, expect, it } from "vitest";
import PlaySetup, { meta } from "./play.setup";

function renderSetup() {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter>
        <PlaySetup />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

describe("PlaySetup", () => {
  it("offers play a friend and play online as the enabled modes", () => {
    // Arrange
    renderSetup();

    // Act
    const friend = screen.getByRole("link", { name: /play a friend/i });
    const online = screen.getByRole("link", { name: /play online/i });
    const computer = screen.getByRole("button", { name: /play the computer/i });

    // Assert
    expect(friend).toBeInTheDocument();
    expect(online).toBeInTheDocument();
    expect(computer).toBeDisabled();
  });

  it("links play a friend to its setup page", () => {
    // Arrange
    renderSetup();

    // Act
    const friend = screen.getByRole("link", { name: /play a friend/i });

    // Assert
    expect(friend).toHaveAttribute("href", "/play/setup/play-with-friends");
  });

  it("links play online to its setup page", () => {
    // Arrange
    renderSetup();

    // Act
    const online = screen.getByRole("link", { name: /play online/i });

    // Assert
    expect(online).toHaveAttribute("href", "/play/setup/play-online");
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
