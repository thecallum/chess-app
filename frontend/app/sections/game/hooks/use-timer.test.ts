import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { playerTimerIsRunning, timeLeftInMs } from "../lib/clocks";
import type { GameStateMessage } from "../lib/game-connection";
import { useTimer } from "./use-timer";

vi.mock("../lib/clocks");

const START = Date.parse("2026-01-01T12:00:00.000Z");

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

function mockTimersRunning(white: boolean, black: boolean) {
  vi.mocked(playerTimerIsRunning).mockImplementation((_state, player) =>
    player === "white" ? white : black,
  );
}

function renderTimer(
  state: GameStateMessage | undefined,
  onTimeUp: () => void = () => {},
) {
  return renderHook((props) => useTimer(props.state, onTimeUp), {
    initialProps: { state },
  });
}

// White's running clock has one second left at START and counts down from there.
function mockWhiteRunningOutOfTime() {
  mockTimersRunning(true, false);
  vi.mocked(timeLeftInMs).mockImplementation((_state, side, now) =>
    side === "white" ? Math.max(0, 1_000 - (now - START)) : 300_000,
  );
}

describe("useTimer", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.useFakeTimers();
    vi.setSystemTime(START);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it.each([
    { white: true, black: false },
    { white: false, black: true },
    { white: false, black: false },
  ])(
    "returns whether each player's timer is running (white: $white, black: $black)",
    ({ white, black }) => {
      // Arrange
      const state = gameState();
      mockTimersRunning(white, black);

      // Act
      const { result } = renderTimer(state);

      // Assert
      expect(playerTimerIsRunning).toHaveBeenCalledWith(state, "white");
      expect(playerTimerIsRunning).toHaveBeenCalledWith(state, "black");
      expect(result.current.white.running).toBe(white);
      expect(result.current.black.running).toBe(black);
    },
  );

  it("doesn't tick when neither player's timer is running", () => {
    // Arrange
    mockTimersRunning(false, false);
    renderTimer(gameState());
    vi.mocked(timeLeftInMs).mockClear();

    // Act
    act(() => vi.advanceTimersByTime(1_000));

    // Assert
    expect(timeLeftInMs).not.toHaveBeenCalled();
  });

  it("updates the time every 200ms while a player's timer is running", () => {
    // Arrange
    const state = gameState();
    mockTimersRunning(true, false);
    renderTimer(state);

    // Act
    act(() => vi.advanceTimersByTime(200));
    const afterOneTick = vi.mocked(timeLeftInMs).mock.lastCall;
    act(() => vi.advanceTimersByTime(200));
    const afterTwoTicks = vi.mocked(timeLeftInMs).mock.lastCall;

    // Assert
    expect(afterOneTick).toEqual([state, "black", START + 200, false]);
    expect(afterTwoTicks).toEqual([state, "black", START + 400, false]);
    expect(timeLeftInMs).toHaveBeenCalledWith(
      state,
      "white",
      START + 400,
      true,
    );
  });

  it("stops ticking when the timer stops", () => {
    // Arrange
    mockTimersRunning(true, false);
    const { rerender } = renderTimer(gameState());
    mockTimersRunning(false, false);
    rerender({ state: gameState({ status: "completed" }) });
    vi.mocked(timeLeftInMs).mockClear();

    // Act
    act(() => vi.advanceTimersByTime(1_000));

    // Assert
    expect(timeLeftInMs).not.toHaveBeenCalled();
  });

  it("returns each player's time left", () => {
    // Arrange
    const state = gameState();
    mockTimersRunning(true, false);
    vi.mocked(timeLeftInMs).mockImplementation((_state, side) =>
      side === "white" ? 120_000 : 90_000,
    );

    // Act
    const { result } = renderTimer(state);

    // Assert
    expect(timeLeftInMs).toHaveBeenCalledWith(state, "white", START, true);
    expect(timeLeftInMs).toHaveBeenCalledWith(state, "black", START, false);
    expect(result.current.white.ms).toBe(120_000);
    expect(result.current.black.ms).toBe(90_000);
  });

  describe("time up", () => {
    it("doesn't call onTimeUp while there is time left", () => {
      // Arrange
      const onTimeUp = vi.fn();
      mockWhiteRunningOutOfTime();
      renderTimer(gameState(), onTimeUp);

      // Act
      act(() => vi.advanceTimersByTime(800));

      // Assert
      expect(onTimeUp).not.toHaveBeenCalled();
    });

    it("calls onTimeUp when the running clock reaches zero", () => {
      // Arrange
      const onTimeUp = vi.fn();
      mockWhiteRunningOutOfTime();
      renderTimer(gameState(), onTimeUp);

      // Act
      act(() => vi.advanceTimersByTime(1_000));

      // Assert
      expect(onTimeUp).toHaveBeenCalledOnce();
    });

    it("calls onTimeUp again every 2 seconds while the clock stays at zero", () => {
      // Arrange: the clock has just reached zero.
      const onTimeUp = vi.fn();
      mockWhiteRunningOutOfTime();
      renderTimer(gameState(), onTimeUp);
      act(() => vi.advanceTimersByTime(1_000));

      // Act
      act(() => vi.advanceTimersByTime(4_000));

      // Assert
      expect(onTimeUp).toHaveBeenCalledTimes(3);
    });

    it("stops calling onTimeUp once the game ends", () => {
      // Arrange: the clock has just reached zero.
      const onTimeUp = vi.fn();
      mockWhiteRunningOutOfTime();
      const { rerender } = renderTimer(gameState(), onTimeUp);
      act(() => vi.advanceTimersByTime(1_000));

      // Act: the game ends, so the clock stops running.
      mockTimersRunning(false, false);
      rerender({ state: gameState({ status: "completed" }) });
      act(() => vi.advanceTimersByTime(4_000));

      // Assert
      expect(onTimeUp).toHaveBeenCalledOnce();
    });

    it("doesn't call onTimeUp for a clock at zero that isn't running", () => {
      // Arrange
      const onTimeUp = vi.fn();
      mockTimersRunning(false, false);
      vi.mocked(timeLeftInMs).mockReturnValue(0);

      // Act
      renderTimer(gameState({ status: "completed" }), onTimeUp);

      // Assert
      expect(onTimeUp).not.toHaveBeenCalled();
    });
  });
});
