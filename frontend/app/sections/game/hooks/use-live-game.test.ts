import { act, renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Game, GameStatus } from "~/lib/api";
import type {
  ConnectionStatus,
  DrawOffer,
  GameStateMessage,
} from "../lib/game-connection";
import { useLiveGame } from "./use-live-game";
import { useGameSession, type MoveResult } from "./use-game-session";

vi.mock("./use-game-session");

const START = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
const AFTER_E4 = "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b KQkq - 0 1";
const BLACK_IN_CHECK =
  "rnbqkbnr/ppppp1pp/8/5p1Q/4P3/8/PPPP1PPP/RNB1KBNR b KQkq - 1 2";

const game: Game = {
  gameId: "g1",
  code: "ABC123",
  colour: "white",
  status: "in_progress",
};

const gameState = (
  overrides: Partial<GameStateMessage> = {},
): GameStateMessage => ({
  gameId: "g1",
  status: "in_progress",
  gameState: START,
  currentMove: 0,
  whiteTimeRemainingMs: 300_000,
  blackTimeRemainingMs: 300_000,
  lastMoveAt: null,
  result: null,
  winner: null,
  drawOffer: null,
  ...overrides,
});

function mockSession({
  state,
  connectionStatus = "connected",
  move = vi.fn(),
  resign = vi.fn(),
  offerDraw = vi.fn(),
  acceptDraw = vi.fn(),
  rejectDraw = vi.fn(),
  withdrawDraw = vi.fn(),
}: {
  state?: GameStateMessage;
  connectionStatus?: ConnectionStatus;
  move?: (...args: unknown[]) => Promise<MoveResult>;
  resign?: () => Promise<MoveResult>;
  offerDraw?: () => Promise<MoveResult>;
  acceptDraw?: () => Promise<MoveResult>;
  rejectDraw?: () => Promise<MoveResult>;
  withdrawDraw?: () => Promise<MoveResult>;
}) {
  vi.mocked(useGameSession).mockReturnValue({
    state,
    connectionStatus,
    move,
    resign,
    abortGame: vi.fn(),
    offerDraw,
    acceptDraw,
    rejectDraw,
    withdrawDraw,
    confirmGameEnd: vi.fn(),
  });
}

function deferredMove() {
  let resolve: (result: MoveResult) => void = () => {};
  const move = vi.fn(
    () => new Promise<MoveResult>((resolveMove) => (resolve = resolveMove)),
  );
  return {
    move,
    resolve: (result: MoveResult) => act(async () => resolve(result)),
  };
}

describe("useLiveGame", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("follows the connection status from the session", () => {
    // Arrange
    mockSession({ connectionStatus: "connecting" });
    const { result, rerender } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Act
    mockSession({ connectionStatus: "reconnecting" });
    rerender();

    // Assert
    expect(result.current.connectionStatus).toBe("reconnecting");
  });

  it("follows the game state from the session", () => {
    // Arrange
    mockSession({ state: gameState() });
    const { result, rerender } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );
    const next = gameState({ gameState: AFTER_E4, currentMove: 1 });

    // Act
    mockSession({ state: next });
    rerender();

    // Assert
    expect(result.current.state).toEqual(next);
    expect(result.current.optimisticState).toEqual(next);
  });

  describe("before the session has a game state", () => {
    it("has no state and allows nothing", () => {
      // Arrange
      mockSession({});

      // Act
      const { result } = renderHook(() =>
        useLiveGame(game, useGameSession(game.gameId)),
      );

      // Assert
      expect(result.current.state).toBeUndefined();
      expect(result.current.optimisticState).toBeUndefined();
      expect(result.current.canMove).toBe(false);
      expect(result.current.canResign).toBe(false);
      expect(result.current.canOfferDraw).toBe(false);
      expect(result.current.canWithdrawDraw).toBe(false);
      expect(result.current.canRespondToDraw).toBe(false);
      expect(result.current.drawWasDeclined).toBe(false);
    });

    it("allows nothing when the game hasn't loaded either", () => {
      // Arrange
      mockSession({});

      // Act
      const { result } = renderHook(() =>
        useLiveGame(undefined, useGameSession("g1")),
      );

      // Assert
      expect(result.current.state).toBeUndefined();
      expect(result.current.canMove).toBe(false);
      expect(result.current.canResign).toBe(false);
      expect(result.current.canOfferDraw).toBe(false);
      expect(result.current.canWithdrawDraw).toBe(false);
      expect(result.current.canRespondToDraw).toBe(false);
      expect(result.current.drawWasDeclined).toBe(false);
    });
  });

  it.each<[string, GameStatus | undefined, boolean]>([
    ["in progress", "in_progress", true],
    ["waiting for an opponent", "waiting", false],
    ["completed", "completed", false],
    ["not yet received", undefined, false],
  ])("canResign is %s: %s", (_name, status, expected) => {
    // Arrange
    mockSession({ state: status && gameState({ status }) });

    // Act
    const { result } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Assert
    expect(result.current.canResign).toBe(expected);
  });

  it("passes the session's resign through", () => {
    // Arrange
    const resign = vi.fn();
    mockSession({ state: gameState(), resign });

    // Act
    const { result } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Assert
    expect(result.current.resign).toBe(resign);
  });

  it.each(["offerDraw", "acceptDraw", "rejectDraw", "withdrawDraw"] as const)(
    "passes the session's %s through",
    (method) => {
      // Arrange
      const action = vi.fn();
      mockSession({ state: gameState(), [method]: action });

      // Act
      const { result } = renderHook(() =>
        useLiveGame(game, useGameSession(game.gameId)),
      );

      // Assert
      expect(result.current[method]).toBe(action);
    },
  );

  describe("draw flags", () => {
    type Flags = {
      canOfferDraw: boolean;
      canWithdrawDraw: boolean;
      canRespondToDraw: boolean;
      drawWasDeclined: boolean;
    };
    const none: Flags = {
      canOfferDraw: false,
      canWithdrawDraw: false,
      canRespondToDraw: false,
      drawWasDeclined: false,
    };

    // Expected flags while the game is in progress. Our colour is white.
    const offers: [string, DrawOffer | null, Flags][] = [
      ["there is no offer", null, { ...none, canOfferDraw: true }],
      [
        "we have offered",
        { offeredBy: "white", status: "offered" },
        { ...none, canWithdrawDraw: true },
      ],
      [
        "the opponent has offered",
        { offeredBy: "black", status: "offered" },
        { ...none, canRespondToDraw: true },
      ],
      [
        "the opponent rejected our offer",
        { offeredBy: "white", status: "rejected" },
        { ...none, canOfferDraw: true, drawWasDeclined: true },
      ],
      [
        "we rejected the opponent's offer",
        { offeredBy: "black", status: "rejected" },
        { ...none, canOfferDraw: true },
      ],
      [
        "we withdrew our offer",
        { offeredBy: "white", status: "withdrawn" },
        { ...none, canOfferDraw: true },
      ],
      [
        "the opponent withdrew their offer",
        { offeredBy: "black", status: "withdrawn" },
        { ...none, canOfferDraw: true },
      ],
    ];

    const cases = offers.flatMap(([label, drawOffer, inProgressFlags]) => [
      {
        label,
        drawOffer,
        status: "in_progress" as GameStatus,
        expected: inProgressFlags,
      },
      { label, drawOffer, status: "waiting" as GameStatus, expected: none },
      { label, drawOffer, status: "completed" as GameStatus, expected: none },
    ]);

    it.each(cases)(
      "when $label and the game is $status",
      ({ drawOffer, status, expected }) => {
        // Arrange
        mockSession({ state: gameState({ status, drawOffer }) });

        // Act
        const { result } = renderHook(() =>
          useLiveGame(game, useGameSession(game.gameId)),
        );

        // Assert
        expect({
          canOfferDraw: result.current.canOfferDraw,
          canWithdrawDraw: result.current.canWithdrawDraw,
          canRespondToDraw: result.current.canRespondToDraw,
          drawWasDeclined: result.current.drawWasDeclined,
        }).toEqual(expected);
      },
    );

    it("has no draw flags before the game state has arrived", () => {
      // Arrange
      mockSession({});

      // Act
      const { result } = renderHook(() =>
        useLiveGame(game, useGameSession(game.gameId)),
      );

      // Assert
      expect({
        canOfferDraw: result.current.canOfferDraw,
        canWithdrawDraw: result.current.canWithdrawDraw,
        canRespondToDraw: result.current.canRespondToDraw,
        drawWasDeclined: result.current.drawWasDeclined,
      }).toEqual(none);
    });
  });

  it("ignores a move before the game state has arrived", () => {
    // Arrange
    const move = vi.fn();
    mockSession({ move });
    const { result } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Act
    act(() => result.current.play({ from: "e2", to: "e4" }));

    // Assert
    expect(move).not.toHaveBeenCalled();
  });

  it("shows a move straight away and keeps it once the server accepts it", async () => {
    // Arrange
    const { move, resolve } = deferredMove();
    mockSession({ state: gameState(), move });
    const { result, rerender } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Act
    act(() => result.current.play({ from: "e2", to: "e4" }));
    const shownWhileSending = result.current.optimisticState?.gameState;
    mockSession({
      state: gameState({ gameState: AFTER_E4, currentMove: 1 }),
      move,
    });
    rerender();
    await resolve({ ok: true });

    // Assert
    expect(move).toHaveBeenCalledWith({ from: "e2", to: "e4" });
    expect(shownWhileSending).toBe(AFTER_E4);
    expect(result.current.optimisticState?.gameState).toBe(AFTER_E4);
  });

  it("shows a move straight away and reverts it when the server rejects it", async () => {
    // Arrange
    const { move, resolve } = deferredMove();
    mockSession({ state: gameState(), move });
    const { result } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Act
    act(() => result.current.play({ from: "e2", to: "e4" }));
    const shownWhileSending = result.current.optimisticState?.gameState;
    await resolve({ ok: false, error: "illegal_move" });

    // Assert
    expect(shownWhileSending).toBe(AFTER_E4);
    expect(result.current.optimisticState?.gameState).toBe(START);
  });

  it.each([
    { fen: START, turn: "white" },
    { fen: AFTER_E4, turn: "black" },
  ])("shows that it is $turn's turn", ({ fen, turn }) => {
    // Arrange
    mockSession({ state: gameState({ gameState: fen }) });

    // Act
    const { result } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Assert
    expect(result.current.turn).toBe(turn);
  });

  it.each<[boolean, string, string, GameStatus]>([
    [true, "it is their turn", START, "in_progress"],
    [false, "it is the opponent's turn", AFTER_E4, "in_progress"],
    [false, "the game is waiting", START, "waiting"],
    [false, "the game is completed", START, "completed"],
  ])("sets canMove to %s when %s", (canMove, _, fen, status) => {
    // Arrange
    mockSession({ state: gameState({ gameState: fen, status }) });

    // Act
    const { result } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Assert
    expect(result.current.canMove).toBe(canMove);
  });

  it.each([
    { label: "in check", fen: BLACK_IN_CHECK, inCheck: true },
    { label: "not in check", fen: START, inCheck: false },
  ])("shows when the side to move is $label", ({ fen, inCheck }) => {
    // Arrange
    mockSession({ state: gameState({ gameState: fen }) });

    // Act
    const { result } = renderHook(() =>
      useLiveGame(game, useGameSession(game.gameId)),
    );

    // Assert
    expect(result.current.inCheck).toBe(inCheck);
  });
});
