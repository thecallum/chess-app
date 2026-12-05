import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ensureSession } from "~/lib/api";
import {
  createQueueConnection,
  type MatchFoundMessage,
  type QueueUpdatedMessage,
} from "../lib/queue-connection";
import { PlayOnlineForm } from "./play-online-form";

vi.mock("~/lib/api", () => ({ ensureSession: vi.fn() }));
vi.mock("../lib/queue-connection");

// The form runs with the real useQueueSession. Only the connection to the server is fake.
function createFakeConnection() {
  let onQueueUpdated: (message: QueueUpdatedMessage) => void = () => {};
  let onMatchFound: (message: MatchFoundMessage) => void = () => {};
  let onClose: () => void = () => {};
  let resolveStart = () => {};
  let rejectStart: (error: Error) => void = () => {};
  const started = new Promise<void>((resolve, reject) => {
    resolveStart = resolve;
    rejectStart = reject;
  });

  const connection = {
    start: vi.fn(() => started),
    stop: vi.fn(() => Promise.resolve()),
    joinQueue: vi.fn(() => Promise.resolve()),
    leaveQueue: vi.fn(() => Promise.resolve()),
    onQueueUpdated: vi.fn((handler) => (onQueueUpdated = handler)),
    onMatchFound: vi.fn((handler) => (onMatchFound = handler)),
    onClose: vi.fn((handler) => (onClose = handler)),
  };

  return {
    connection,
    resolveStart: () => act(async () => resolveStart()),
    rejectStart: () => act(async () => rejectStart(new Error("failed"))),
    emitQueueUpdated: (message: QueueUpdatedMessage) =>
      act(() => onQueueUpdated(message)),
    emitMatchFound: (message: MatchFoundMessage) =>
      act(() => onMatchFound(message)),
    emitClose: () => act(() => onClose()),
  };
}

type FakeConnection = ReturnType<typeof createFakeConnection>;

// Renders the form and waits for the first connection to start, unless told not to.
async function renderForm(fake: FakeConnection, { start = true } = {}) {
  vi.mocked(createQueueConnection).mockReturnValue(fake.connection);
  await act(async () => {
    render(
      <MemoryRouter>
        <Routes>
          <Route path="/" element={<PlayOnlineForm />} />
          <Route path="/play/games/:gameId" element={<p>Game page</p>} />
        </Routes>
      </MemoryRouter>,
    );
  });
  if (start) await fake.resolveStart();
}

const joinButton = () => screen.getByRole("button", { name: /join queue/i });
const leaveButton = () => screen.getByRole("button", { name: /leave queue/i });
const status = () => screen.getByRole("status");

describe("PlayOnlineForm integration", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.spyOn(console, "error").mockImplementation(() => {});
    vi.mocked(ensureSession).mockResolvedValue(undefined);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("connects, then shows the queue size as the server sends it", async () => {
    // Arrange
    const fake = createFakeConnection();
    await renderForm(fake, { start: false });
    expect(status()).toHaveTextContent("Connecting…");
    expect(joinButton()).toBeDisabled();

    // Act
    await fake.resolveStart();
    await fake.emitQueueUpdated({ playersWaiting: 3 });

    // Assert
    expect(joinButton()).toBeEnabled();
    expect(status()).toHaveTextContent("3 players waiting");
  });

  it("joins the queue and shows that it is searching", async () => {
    // Arrange
    const user = userEvent.setup();
    const fake = createFakeConnection();
    await renderForm(fake);

    // Act
    await user.click(joinButton());

    // Assert
    expect(fake.connection.joinQueue).toHaveBeenCalledTimes(1);
    expect(status()).toHaveTextContent("Looking for an opponent…");
    expect(screen.getByRole("timer")).toHaveTextContent("0:00");
    expect(leaveButton()).toBeInTheDocument();
  });

  it("keeps the queue size up to date while searching", async () => {
    // Arrange
    const user = userEvent.setup();
    const fake = createFakeConnection();
    await renderForm(fake);
    await user.click(joinButton());

    // Act
    await fake.emitQueueUpdated({ playersWaiting: 5 });

    // Assert
    expect(status()).toHaveTextContent("5 players waiting");
  });

  it("goes back to joinable after leaving the queue", async () => {
    // Arrange
    const user = userEvent.setup();
    const fake = createFakeConnection();
    await renderForm(fake);
    await user.click(joinButton());

    // Act
    await user.click(leaveButton());

    // Assert
    expect(fake.connection.leaveQueue).toHaveBeenCalledTimes(1);
    expect(joinButton()).toBeEnabled();
    expect(screen.queryByRole("timer")).not.toBeInTheDocument();
  });

  it("goes to the game when a match is found", async () => {
    // Arrange
    const user = userEvent.setup();
    const fake = createFakeConnection();
    await renderForm(fake);
    await user.click(joinButton());

    // Act
    await fake.emitMatchFound({ gameId: "g1" });

    // Assert
    expect(screen.getByText("Game page")).toBeInTheDocument();
  });

  it("explains when the player is already searching in another tab", async () => {
    // Arrange
    const user = userEvent.setup();
    const fake = createFakeConnection();
    fake.connection.joinQueue.mockRejectedValue(new Error("already_queued"));
    await renderForm(fake);

    // Act
    await user.click(joinButton());

    // Assert
    expect(screen.getByRole("alert")).toHaveTextContent(
      "You're already searching in another tab.",
    );
    expect(joinButton()).toBeEnabled();
  });

  it("shows that the connection was lost when it can't start", async () => {
    // Arrange
    const fake = createFakeConnection();
    await renderForm(fake, { start: false });

    // Act
    await fake.rejectStart();

    // Assert
    expect(status()).toHaveTextContent(
      "Connection lost. You've left the queue.",
    );
    expect(
      screen.getByRole("button", { name: /reconnect/i }),
    ).toBeInTheDocument();
  });

  it("can reconnect after the connection drops while searching", async () => {
    // Arrange
    const user = userEvent.setup();
    const first = createFakeConnection();
    const second = createFakeConnection();
    vi.mocked(createQueueConnection)
      .mockReturnValueOnce(first.connection)
      .mockReturnValueOnce(second.connection);
    await act(async () => {
      render(
        <MemoryRouter>
          <PlayOnlineForm />
        </MemoryRouter>,
      );
    });
    await first.resolveStart();
    await user.click(joinButton());
    await first.emitClose();
    expect(status()).toHaveTextContent(
      "Connection lost. You've left the queue.",
    );
    expect(screen.queryByRole("timer")).not.toBeInTheDocument();

    // Act
    await user.click(screen.getByRole("button", { name: /reconnect/i }));
    await second.resolveStart();

    // Assert: a new connection is open, and the player isn't searching.
    expect(createQueueConnection).toHaveBeenCalledTimes(2);
    expect(first.connection.stop).toHaveBeenCalledTimes(1);
    expect(joinButton()).toBeEnabled();
  });
});
