import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { Game } from "~/lib/api";
import { WaitingForOpponent } from "./waiting-for-opponent";

// A game just created by this player, as the API returns it on first load.
const game: Game = {
  gameId: "088f2076-e370-463a-ae70-5410f1f34d46",
  code: "AE4905C80F4B4B32BA34C8F4C843DABF",
  colour: "white",
  status: "waiting",
};

describe("WaitingForOpponent", () => {
  it.each(["white", "black"] as const)(
    "shows that the player will play %s",
    (colour) => {
      // Act
      render(
        <WaitingForOpponent game={{ ...game, colour }} onAbort={vi.fn()} />,
      );

      // Assert
      expect(
        screen.getByText(new RegExp(`you will play as ${colour}`, "i")),
      ).toBeInTheDocument();
    },
  );

  it("shows that it is waiting for the opponent", () => {
    // Act
    render(<WaitingForOpponent game={game} onAbort={vi.fn()} />);

    // Assert
    expect(
      screen.getByRole("heading", { name: /waiting for your opponent/i }),
    ).toBeInTheDocument();
  });

  it("shows the invite code to share", () => {
    // Act
    render(<WaitingForOpponent game={game} onAbort={vi.fn()} />);

    // Assert
    expect(screen.getByLabelText(/invite code/i)).toHaveValue(game.code);
  });

  it("copies the invite link when the link button is clicked", async () => {
    // Arrange
    const user = userEvent.setup();
    render(<WaitingForOpponent game={game} onAbort={vi.fn()} />);

    // Act
    await user.click(screen.getByRole("button", { name: /copy invite link/i }));

    // Assert
    const copied = await navigator.clipboard.readText();
    expect(copied).toBe(`${window.location.origin}/play/join/${game.code}`);
  });

  it("copies just the code when the code button is clicked", async () => {
    // Arrange
    const user = userEvent.setup();
    render(<WaitingForOpponent game={game} onAbort={vi.fn()} />);

    // Act
    await user.click(screen.getByRole("button", { name: /copy code/i }));

    // Assert
    const copied = await navigator.clipboard.readText();
    expect(copied).toBe(game.code);
  });

  it("shows Copied on the link button after copying the link", async () => {
    // Arrange
    const user = userEvent.setup();
    render(<WaitingForOpponent game={game} onAbort={vi.fn()} />);

    // Act
    await user.click(screen.getByRole("button", { name: /copy invite link/i }));

    // Assert
    expect(screen.getByRole("button", { name: "Copied" })).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: /copy code/i }),
    ).toBeInTheDocument();
  });

  it("aborts the game when the abort button is clicked", async () => {
    // Arrange
    const user = userEvent.setup();
    const onAbort = vi.fn();
    render(<WaitingForOpponent game={game} onAbort={onAbort} />);

    // Act
    await user.click(screen.getByRole("button", { name: /abort game/i }));

    // Assert
    expect(onAbort).toHaveBeenCalledOnce();
  });
});
