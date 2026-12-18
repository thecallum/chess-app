import { act, renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  createGameConnection,
  type ConnectionStatus,
  type GameStateMessage,
} from "../lib/game-connection";
import { useGameSession } from "./use-game-session";

vi.mock("../lib/game-connection");

function createFakeConnection() {
  let onGameState: (state: GameStateMessage) => void = () => {};
  let onStatusChange: (status: ConnectionStatus) => void = () => {};
  let resolveStart = () => {};
  let rejectStart: (error: Error) => void = () => {};
  const started = new Promise<void>((resolve, reject) => {
    resolveStart = resolve;
    rejectStart = reject;
  });

  const connection = {
    start: vi.fn(() => started),
    stop: vi.fn(() => Promise.resolve()),
    sendMove: vi.fn(() => Promise.resolve()),
    resign: vi.fn(() => Promise.resolve()),
    abortGame: vi.fn(() => Promise.resolve()),
    offerDraw: vi.fn(() => Promise.resolve()),
    acceptDraw: vi.fn(() => Promise.resolve()),
    rejectDraw: vi.fn(() => Promise.resolve()),
    withdrawDraw: vi.fn(() => Promise.resolve()),
    confirmGameEnd: vi.fn(() => Promise.resolve()),
    onGameState: vi.fn((handler) => (onGameState = handler)),
    onStatusChange: vi.fn((handler) => (onStatusChange = handler)),
  };

  return {
    connection,
    resolveStart: () => act(async () => resolveStart()),
    rejectStart: () => act(async () => rejectStart(new Error("failed"))),
    emitState: (state: GameStateMessage) => act(() => onGameState(state)),
    emitStatus: (status: ConnectionStatus) => act(() => onStatusChange(status)),
  };
}

const gameState = (
  overrides: Partial<GameStateMessage> = {},
): GameStateMessage => ({
  gameId: "g1",
  status: "in_progress",
  gameState: "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1",
  currentMove: 3,
  whiteTimeRemainingMs: 300_000,
  blackTimeRemainingMs: 300_000,
  lastMoveAt: null,
  result: null,
  winner: null,
  drawOffer: null,
  ...overrides,
});

function setup() {
  const fake = createFakeConnection();
  vi.mocked(createGameConnection).mockReturnValue(fake.connection);
  return fake;
}

describe("useGameSession", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.spyOn(console, "error").mockImplementation(() => {});
  });

  it("is connecting with no state before the connection starts", () => {
    // Arrange
    setup();

    // Act
    const { result } = renderHook(() => useGameSession("g1"));

    // Assert
    expect(result.current.connectionStatus).toBe("connecting");
    expect(result.current.state).toBeUndefined();
    expect(createGameConnection).toHaveBeenCalledWith("g1");
  });

  it("is connected once the connection starts", async () => {
    // Arrange
    const fake = setup();
    const { result } = renderHook(() => useGameSession("g1"));

    // Act
    await fake.resolveStart();

    // Assert
    expect(result.current.connectionStatus).toBe("connected");
  });

  it("is disconnected when the connection fails to start", async () => {
    // Arrange
    const fake = setup();
    const { result } = renderHook(() => useGameSession("g1"));

    // Act
    await fake.rejectStart();

    // Assert
    expect(result.current.connectionStatus).toBe("disconnected");
  });

  it("updates the state when the server sends one", () => {
    // Arrange
    const fake = setup();
    const { result } = renderHook(() => useGameSession("g1"));
    const next = gameState();

    // Act
    fake.emitState(next);

    // Assert
    expect(result.current.state).toEqual(next);
  });

  it.each<ConnectionStatus>(["reconnecting", "connected", "disconnected"])(
    "follows the connection status when it changes to %s",
    (status) => {
      // Arrange
      const fake = setup();
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      fake.emitStatus(status);

      // Assert
      expect(result.current.connectionStatus).toBe(status);
    },
  );

  it("stops the connection and ignores later events after unmounting", () => {
    // Arrange
    const fake = setup();
    const { result, unmount } = renderHook(() => useGameSession("g1"));

    // Act
    unmount();
    fake.emitStatus("disconnected");
    fake.emitState(gameState());

    // Assert
    expect(fake.connection.stop).toHaveBeenCalled();
    expect(result.current.connectionStatus).toBe("connecting");
    expect(result.current.state).toBeUndefined();
  });

  it("replaces the connection when the game changes", () => {
    // Arrange
    const first = setup();
    const { rerender } = renderHook(({ gameId }) => useGameSession(gameId), {
      initialProps: { gameId: "g1" },
    });
    setup();

    // Act
    rerender({ gameId: "g2" });

    // Assert
    expect(first.connection.stop).toHaveBeenCalled();
    expect(createGameConnection).toHaveBeenLastCalledWith("g2");
  });

  describe("move", () => {
    it("is not connected before any state arrives", async () => {
      // Arrange
      const fake = setup();
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      const moveResult = await result.current.move({ from: "e2", to: "e4" });

      // Assert
      expect(moveResult).toEqual({ ok: false, error: "not_connected" });
      expect(fake.connection.sendMove).not.toHaveBeenCalled();
    });

    it("sends the move against the current move number", async () => {
      // Arrange
      const fake = setup();
      const { result } = renderHook(() => useGameSession("g1"));
      fake.emitState(gameState({ currentMove: 7 }));

      // Act
      const moveResult = await result.current.move({ from: "e2", to: "e4" });

      // Assert
      expect(moveResult).toEqual({ ok: true });
      expect(fake.connection.sendMove).toHaveBeenCalledWith(7, {
        from: "e2",
        to: "e4",
      });
    });

    it("returns the error when sending fails", async () => {
      // Arrange
      const fake = setup();
      fake.connection.sendMove.mockRejectedValue(new Error("illegal_move"));
      const { result } = renderHook(() => useGameSession("g1"));
      fake.emitState(gameState());

      // Act
      const moveResult = await result.current.move({ from: "e2", to: "e5" });

      // Assert
      expect(moveResult).toEqual({ ok: false, error: "illegal_move" });
    });
  });

  describe("resign", () => {
    it("is not connected once the connection has stopped", async () => {
      // Arrange
      const fake = setup();
      const { result, unmount } = renderHook(() => useGameSession("g1"));
      unmount();

      // Act
      const resignResult = await result.current.resign();

      // Assert
      expect(resignResult).toEqual({ ok: false, error: "not_connected" });
      expect(fake.connection.resign).not.toHaveBeenCalled();
    });

    it("resigns without waiting for a game state", async () => {
      // Arrange
      const fake = setup();
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      const resignResult = await result.current.resign();

      // Assert
      expect(resignResult).toEqual({ ok: true });
      expect(fake.connection.resign).toHaveBeenCalledOnce();
    });

    it("returns the error when resigning fails", async () => {
      // Arrange
      const fake = setup();
      fake.connection.resign.mockRejectedValue(new Error("game_not_active"));
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      const resignResult = await result.current.resign();

      // Assert
      expect(resignResult).toEqual({ ok: false, error: "game_not_active" });
    });
  });

  describe("abortGame", () => {
    it("is not connected once the connection has stopped", async () => {
      // Arrange
      const fake = setup();
      const { result, unmount } = renderHook(() => useGameSession("g1"));
      unmount();

      // Act
      const abortResult = await result.current.abortGame();

      // Assert
      expect(abortResult).toEqual({ ok: false, error: "not_connected" });
      expect(fake.connection.abortGame).not.toHaveBeenCalled();
    });

    it("aborts without waiting for a game state", async () => {
      // Arrange
      const fake = setup();
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      const abortResult = await result.current.abortGame();

      // Assert
      expect(abortResult).toEqual({ ok: true });
      expect(fake.connection.abortGame).toHaveBeenCalledOnce();
    });

    it("returns the error when aborting fails", async () => {
      // Arrange
      const fake = setup();
      fake.connection.abortGame.mockRejectedValue(
        new Error("game_not_waiting"),
      );
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      const abortResult = await result.current.abortGame();

      // Assert
      expect(abortResult).toEqual({ ok: false, error: "game_not_waiting" });
    });
  });

  describe.each([
    "offerDraw",
    "acceptDraw",
    "rejectDraw",
    "withdrawDraw",
  ] as const)("%s", (method) => {
    it("is not connected once the connection has stopped", async () => {
      // Arrange
      const fake = setup();
      const { result, unmount } = renderHook(() => useGameSession("g1"));
      unmount();

      // Act
      const drawResult = await result.current[method]();

      // Assert
      expect(drawResult).toEqual({ ok: false, error: "not_connected" });
      expect(fake.connection[method]).not.toHaveBeenCalled();
    });

    it("sends the request without waiting for a game state", async () => {
      // Arrange
      const fake = setup();
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      const drawResult = await result.current[method]();

      // Assert
      expect(drawResult).toEqual({ ok: true });
      expect(fake.connection[method]).toHaveBeenCalledOnce();
    });

    it("returns the error when the request fails", async () => {
      // Arrange
      const fake = setup();
      fake.connection[method].mockRejectedValue(new Error("game_not_active"));
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      const drawResult = await result.current[method]();

      // Assert
      expect(drawResult).toEqual({ ok: false, error: "game_not_active" });
    });
  });

  describe("confirmGameEnd", () => {
    it("asks the connection to confirm the game has ended", () => {
      // Arrange
      const fake = setup();
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      result.current.confirmGameEnd();

      // Assert
      expect(fake.connection.confirmGameEnd).toHaveBeenCalledOnce();
    });

    it("logs the error when the request fails", async () => {
      // Arrange
      const fake = setup();
      const error = new Error("access_denied");
      fake.connection.confirmGameEnd.mockRejectedValue(error);
      const { result } = renderHook(() => useGameSession("g1"));

      // Act
      await act(async () => result.current.confirmGameEnd());

      // Assert
      expect(console.error).toHaveBeenCalledWith(error);
    });

    it("stays the same function between renders", () => {
      // Arrange
      const fake = setup();
      const { result } = renderHook(() => useGameSession("g1"));
      const first = result.current.confirmGameEnd;

      // Act
      fake.emitState(gameState());

      // Assert
      expect(result.current.confirmGameEnd).toBe(first);
    });
  });
});
