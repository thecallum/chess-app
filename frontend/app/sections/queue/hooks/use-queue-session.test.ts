import { act, renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ensureSession } from "~/lib/api";
import {
  createQueueConnection,
  type MatchFoundMessage,
  type QueueUpdatedMessage,
} from "../lib/queue-connection";
import { useQueueSession } from "./use-queue-session";

const router = vi.hoisted(() => ({ navigate: vi.fn() }));

vi.mock("react-router", () => ({ useNavigate: () => router.navigate }));
vi.mock("~/lib/api", () => ({ ensureSession: vi.fn() }));
vi.mock("../lib/queue-connection");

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

function setup() {
  const fake = createFakeConnection();
  vi.mocked(createQueueConnection).mockReturnValue(fake.connection);
  vi.mocked(ensureSession).mockResolvedValue(undefined);
  return fake;
}

// A hook whose connection has started and is idle.
async function setupIdle() {
  const fake = setup();
  const hook = renderHook(() => useQueueSession());
  await fake.resolveStart();
  return { fake, ...hook };
}

describe("useQueueSession", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.spyOn(console, "error").mockImplementation(() => {});
  });

  it("is connecting with no player count before the connection starts", () => {
    // Arrange
    setup();

    // Act
    const { result } = renderHook(() => useQueueSession());

    // Assert
    expect(result.current.status).toBe("connecting");
    expect(result.current.playersWaiting).toBeUndefined();
    expect(result.current.error).toBeUndefined();
    expect(createQueueConnection).toHaveBeenCalledTimes(1);
  });

  it("is idle once the connection starts", async () => {
    // Arrange
    const fake = setup();
    const { result } = renderHook(() => useQueueSession());

    // Act
    await fake.resolveStart();

    // Assert
    expect(result.current.status).toBe("idle");
  });

  it("makes sure the guest session exists before starting the connection", async () => {
    // Arrange
    const fake = setup();
    renderHook(() => useQueueSession());

    // Act
    await fake.resolveStart();

    // Assert
    expect(ensureSession).toHaveBeenCalledBefore(fake.connection.start);
  });

  it("is disconnected when the connection fails to start", async () => {
    // Arrange
    const fake = setup();
    const { result } = renderHook(() => useQueueSession());

    // Act
    await fake.rejectStart();

    // Assert
    expect(result.current.status).toBe("disconnected");
  });

  it("is disconnected when the guest session can't be created", async () => {
    // Arrange
    const fake = setup();
    vi.mocked(ensureSession).mockRejectedValue(new Error("session_failed"));
    const { result } = renderHook(() => useQueueSession());

    // Act
    await fake.resolveStart();

    // Assert
    expect(result.current.status).toBe("disconnected");
    expect(fake.connection.start).not.toHaveBeenCalled();
  });

  it("updates the player count when the server sends one", async () => {
    // Arrange
    const { fake, result } = await setupIdle();

    // Act
    fake.emitQueueUpdated({ playersWaiting: 4 });

    // Assert
    expect(result.current.playersWaiting).toBe(4);
  });

  it("goes to the game when a match is found", async () => {
    // Arrange
    const { fake } = await setupIdle();

    // Act
    fake.emitMatchFound({ gameId: "g1" });

    // Assert
    expect(router.navigate).toHaveBeenCalledWith("/play/games/g1");
  });

  it("is disconnected when the connection closes", async () => {
    // Arrange
    const { fake, result } = await setupIdle();

    // Act
    fake.emitClose();

    // Assert
    expect(result.current.status).toBe("disconnected");
  });

  describe("join", () => {
    it("joins the queue and starts searching", async () => {
      // Arrange
      const { fake, result } = await setupIdle();

      // Act
      await act(async () => result.current.join());

      // Assert
      expect(fake.connection.joinQueue).toHaveBeenCalledTimes(1);
      expect(result.current.status).toBe("searching");
      expect(result.current.error).toBeUndefined();
    });

    it("explains when the player is already searching in another tab", async () => {
      // Arrange
      const { fake, result } = await setupIdle();
      fake.connection.joinQueue.mockRejectedValue(new Error("already_queued"));

      // Act
      await act(async () => result.current.join());

      // Assert
      expect(result.current.status).toBe("idle");
      expect(result.current.error).toBe(
        "You're already searching in another tab.",
      );
    });

    it("shows a general error for any other failure", async () => {
      // Arrange
      const { fake, result } = await setupIdle();
      fake.connection.joinQueue.mockRejectedValue(new Error("boom"));

      // Act
      await act(async () => result.current.join());

      // Assert
      expect(result.current.status).toBe("idle");
      expect(result.current.error).toBe(
        "Couldn't join the queue. Please try again.",
      );
    });
  });

  describe("leave", () => {
    it("leaves the queue and goes back to idle", async () => {
      // Arrange
      const { fake, result } = await setupIdle();
      await act(async () => result.current.join());

      // Act
      await act(async () => result.current.leave());

      // Assert
      expect(fake.connection.leaveQueue).toHaveBeenCalledTimes(1);
      expect(result.current.status).toBe("idle");
    });

    it("shows an error and keeps searching when leaving fails", async () => {
      // Arrange
      const { fake, result } = await setupIdle();
      await act(async () => result.current.join());
      fake.connection.leaveQueue.mockRejectedValue(new Error("boom"));

      // Act
      await act(async () => result.current.leave());

      // Assert
      expect(result.current.status).toBe("searching");
      expect(result.current.error).toBe(
        "Couldn't leave the queue. Please try again.",
      );
    });
  });

  describe("reconnect", () => {
    it("starts a new connection and clears the error", async () => {
      // Arrange
      const { fake, result } = await setupIdle();
      fake.connection.joinQueue.mockRejectedValue(new Error("boom"));
      await act(async () => result.current.join());
      fake.emitClose();
      // The new connection never finishes starting, so the status stays connecting.
      fake.connection.start.mockReturnValue(new Promise<void>(() => {}));

      // Act
      await act(async () => result.current.reconnect());

      // Assert
      expect(result.current.status).toBe("connecting");
      expect(result.current.error).toBeUndefined();
      expect(createQueueConnection).toHaveBeenCalledTimes(2);
      expect(fake.connection.stop).toHaveBeenCalledTimes(1);
    });
  });

  it("stops the connection and ignores later events after unmounting", async () => {
    // Arrange
    const { fake, result, unmount } = await setupIdle();

    // Act
    unmount();
    fake.emitQueueUpdated({ playersWaiting: 9 });
    fake.emitMatchFound({ gameId: "g1" });

    // Assert
    expect(fake.connection.stop).toHaveBeenCalledTimes(1);
    expect(result.current.playersWaiting).toBeUndefined();
    expect(router.navigate).not.toHaveBeenCalled();
  });
});
