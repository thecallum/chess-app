import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useQueueSession } from "../hooks/use-queue-session";
import { PlayOnlineForm } from "./play-online-form";

vi.mock("../hooks/use-queue-session");

type Session = ReturnType<typeof useQueueSession>;

const join = vi.fn();
const leave = vi.fn();
const reconnect = vi.fn();

function renderForm(session: Partial<Session> = {}) {
  vi.mocked(useQueueSession).mockReturnValue({
    status: "idle",
    playersWaiting: undefined,
    error: undefined,
    join,
    leave,
    reconnect,
    ...session,
  });
  render(<PlayOnlineForm />);
}

describe("PlayOnlineForm", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  describe("connecting", () => {
    it("says it is connecting and can't be joined yet", () => {
      // Arrange
      renderForm({ status: "connecting" });

      // Assert
      expect(screen.getByRole("status")).toHaveTextContent("Connecting…");
      expect(
        screen.getByRole("button", { name: /join queue/i }),
      ).toBeDisabled();
    });
  });

  describe("idle", () => {
    it("offers to join the queue", () => {
      // Arrange
      renderForm({ status: "idle" });

      // Assert
      expect(screen.getByRole("button", { name: /join queue/i })).toBeEnabled();
      expect(screen.queryByRole("timer")).not.toBeInTheDocument();
    });

    it("joins the queue when the button is clicked", async () => {
      // Arrange
      const user = userEvent.setup();
      renderForm({ status: "idle" });

      // Act
      await user.click(screen.getByRole("button", { name: /join queue/i }));

      // Assert
      expect(join).toHaveBeenCalledTimes(1);
    });

    it("shows how many players are waiting", () => {
      // Arrange
      renderForm({ status: "idle", playersWaiting: 3 });

      // Assert
      expect(screen.getByRole("status")).toHaveTextContent("3 players waiting");
    });

    it("says player, not players, when one is waiting", () => {
      // Arrange
      renderForm({ status: "idle", playersWaiting: 1 });

      // Assert
      expect(screen.getByRole("status")).toHaveTextContent("1 player waiting");
    });

    it("shows no count until the server has sent one", () => {
      // Arrange
      renderForm({ status: "idle", playersWaiting: undefined });

      // Assert
      expect(screen.getByRole("status")).toBeEmptyDOMElement();
    });
  });

  describe("searching", () => {
    it("shows that it is looking for an opponent, with the count", () => {
      // Arrange
      renderForm({ status: "searching", playersWaiting: 2 });

      // Assert
      expect(screen.getByRole("status")).toHaveTextContent(
        "Looking for an opponent… 2 players waiting",
      );
    });

    it("offers to leave the queue instead of joining it", () => {
      // Arrange
      renderForm({ status: "searching" });

      // Assert
      expect(
        screen.getByRole("button", { name: /leave queue/i }),
      ).toBeInTheDocument();
      expect(
        screen.queryByRole("button", { name: /join queue/i }),
      ).not.toBeInTheDocument();
    });

    it("leaves the queue when the button is clicked", async () => {
      // Arrange
      const user = userEvent.setup();
      renderForm({ status: "searching" });

      // Act
      await user.click(screen.getByRole("button", { name: /leave queue/i }));

      // Assert
      expect(leave).toHaveBeenCalledTimes(1);
    });

    it("shows a timer that starts at 0:00 and counts up", () => {
      // Arrange
      vi.useFakeTimers();
      renderForm({ status: "searching" });
      expect(screen.getByRole("timer")).toHaveTextContent("0:00");

      // Act
      act(() => {
        vi.advanceTimersByTime(65_000);
      });

      // Assert
      expect(screen.getByRole("timer")).toHaveTextContent("1:05");
    });
  });

  describe("disconnected", () => {
    it("says the player has left the queue", () => {
      // Arrange
      renderForm({ status: "disconnected" });

      // Assert
      expect(screen.getByRole("status")).toHaveTextContent(
        "Connection lost. You've left the queue.",
      );
    });

    it("reconnects when the button is clicked", async () => {
      // Arrange
      const user = userEvent.setup();
      renderForm({ status: "disconnected" });

      // Act
      await user.click(screen.getByRole("button", { name: /reconnect/i }));

      // Assert
      expect(reconnect).toHaveBeenCalledTimes(1);
      expect(
        screen.queryByRole("button", { name: /join queue/i }),
      ).not.toBeInTheDocument();
    });
  });

  describe("error", () => {
    it("shows the error", () => {
      // Arrange
      renderForm({ error: "Couldn't join the queue. Please try again." });

      // Assert
      expect(screen.getByRole("alert")).toHaveTextContent(
        "Couldn't join the queue. Please try again.",
      );
    });

    it("shows no alert when there is no error", () => {
      // Arrange
      renderForm({ error: undefined });

      // Assert
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    });
  });
});
