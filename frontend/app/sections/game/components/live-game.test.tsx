import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Game, GameStatus } from "~/lib/api";
import { useLiveGame } from "../hooks/use-live-game";
import type {
  ConnectionStatus,
  GameStateMessage,
} from "../lib/game-connection";
import type { GameSession, MoveResult } from "../hooks/use-game-session";
import { LiveGame } from "./live-game";

vi.mock("../hooks/use-live-game");
vi.mock("./waiting-for-opponent", () => ({
  WaitingForOpponent: () => <p>Waiting for opponent</p>,
}));
vi.mock("./game-status-bar", () => ({
  GameStatusBar: () => <p>Status bar</p>,
}));
vi.mock("./game-timer", () => ({ GameTimer: () => <p>Timer</p> }));
const board = vi.hoisted(() => ({
  props: undefined as { showNotation?: boolean } | undefined,
}));

vi.mock("./chess-board", () => ({
  ChessBoard: (props: { showNotation?: boolean }) => {
    board.props = props;
    return <p>Board</p>;
  },
}));
vi.mock("./game-over-menu", () => ({ GameOverMenu: () => <p>Game over</p> }));
vi.mock("./resign-button", () => ({
  ResignButton: ({ onResign }: { onResign: () => void }) => (
    <button onClick={onResign}>Resign</button>
  ),
}));
vi.mock("./connection-menu", () => ({
  ConnectionMenu: () => <p>Connection menu</p>,
}));

// useLiveGame is mocked, so the session is never read.
const session = {} as GameSession;

const game = (status: GameStatus = "in_progress"): Game => ({
  gameId: "g1",
  code: "ABC123",
  colour: "white",
  status,
});

const gameState = (status: GameStatus): GameStateMessage => ({
  gameId: "g1",
  status,
  gameState: "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1",
  currentMove: 1,
  whiteTimeRemainingMs: 300_000,
  blackTimeRemainingMs: 300_000,
  lastMoveAt: null,
  result: null,
  winner: null,
  drawOffer: null,
});

function mockHandler({
  state,
  connectionStatus = "connected",
  canResign = false,
  resign = vi.fn(),
}: {
  state?: GameStateMessage;
  connectionStatus?: ConnectionStatus;
  canResign?: boolean;
  resign?: () => Promise<MoveResult>;
}) {
  vi.mocked(useLiveGame).mockReturnValue({
    state,
    optimisticState: state,
    connectionStatus,
    turn: "white",
    inCheck: false,
    canMove: true,
    canResign,
    canOfferDraw: false,
    canWithdrawDraw: false,
    canRespondToDraw: false,
    drawWasDeclined: false,
    play: vi.fn(),
    resign,
    abortGame: vi.fn(),
    offerDraw: vi.fn(),
    acceptDraw: vi.fn(),
    rejectDraw: vi.fn(),
    withdrawDraw: vi.fn(),
    confirmGameEnd: vi.fn(),
  });
}

describe("LiveGame", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    board.props = undefined;
  });

  describe("before the game has loaded", () => {
    beforeEach(() => {
      mockHandler({ state: undefined });
    });

    it("shows the timer", () => {
      // Act
      render(<LiveGame game={undefined} session={session} />);

      // Assert
      expect(screen.getByText("Timer")).toBeInTheDocument();
    });

    it("shows the resign button in the toolbar", () => {
      // Act
      render(<LiveGame game={undefined} session={session} />);

      // Assert
      expect(
        within(screen.getByRole("toolbar")).getByRole("button", {
          name: "Resign",
        }),
      ).toBeInTheDocument();
    });

    it("shows the draw controls with the option to propose a draw", () => {
      // Act
      render(<LiveGame game={undefined} session={session} />);

      // Assert
      expect(
        within(screen.getByRole("toolbar")).getByRole("button", {
          name: /propose a draw/i,
        }),
      ).toBeInTheDocument();
    });

    it("shows the board with a loading message", () => {
      // Act
      render(<LiveGame game={undefined} session={session} />);

      // Assert
      expect(screen.getByText("Board")).toBeInTheDocument();
      expect(screen.getByText(/loading game/i)).toBeInTheDocument();
    });

    it("hides the board notation, because the orientation isn't known yet", () => {
      // Act
      render(<LiveGame game={undefined} session={session} />);

      // Assert
      expect(board.props?.showNotation).toBe(false);
    });

    it("doesn't show the status bar, the waiting panel or the game over menu", () => {
      // Act
      render(<LiveGame game={undefined} session={session} />);

      // Assert
      expect(screen.queryByText("Status bar")).not.toBeInTheDocument();
      expect(
        screen.queryByText("Waiting for opponent"),
      ).not.toBeInTheDocument();
      expect(screen.queryByText("Game over")).not.toBeInTheDocument();
    });

    it("shows the board notation once the game has loaded", () => {
      // Act
      render(<LiveGame game={game()} session={session} />);

      // Assert
      expect(board.props?.showNotation).toBe(true);
    });
  });

  describe("waiting for opponent", () => {
    it.each([
      {
        when: "the page load says waiting",
        pageStatus: "waiting" as const,
        state: undefined,
      },
      {
        when: "the live state says waiting",
        pageStatus: "in_progress" as const,
        state: gameState("waiting"),
      },
    ])("shows the waiting panel when $when", ({ pageStatus, state }) => {
      // Arrange
      mockHandler({ state });

      // Act
      render(<LiveGame game={game(pageStatus)} session={session} />);

      // Assert
      expect(screen.getByText("Waiting for opponent")).toBeInTheDocument();
    });

    it.each([
      {
        when: "the page load says in progress",
        pageStatus: "in_progress" as const,
        state: undefined,
      },
      {
        when: "the live state says in progress",
        pageStatus: "waiting" as const,
        state: gameState("in_progress"),
      },
    ])("doesn't show the waiting panel when $when", ({ pageStatus, state }) => {
      // Arrange
      mockHandler({ state });

      // Act
      render(<LiveGame game={game(pageStatus)} session={session} />);

      // Assert
      expect(
        screen.queryByText("Waiting for opponent"),
      ).not.toBeInTheDocument();
    });
  });

  describe("status bar", () => {
    it("shows the status bar once the game is under way", () => {
      // Arrange
      mockHandler({ state: gameState("in_progress") });

      // Act
      render(<LiveGame game={game()} session={session} />);

      // Assert
      expect(screen.getByText("Status bar")).toBeInTheDocument();
    });

    it.each([
      { when: "the state hasn't loaded", state: undefined },
      { when: "waiting for an opponent", state: gameState("waiting") },
    ])("doesn't show the status bar when $when", ({ state }) => {
      // Arrange
      mockHandler({ state });

      // Act
      render(<LiveGame game={game()} session={session} />);

      // Assert
      expect(screen.queryByText("Status bar")).not.toBeInTheDocument();
    });
  });

  it("shows the timer", () => {
    // Arrange
    mockHandler({ state: gameState("in_progress") });

    // Act
    render(<LiveGame game={game()} session={session} />);

    // Assert
    expect(screen.getByText("Timer")).toBeInTheDocument();
  });

  it("shows a resign button in the toolbar that resigns the game", async () => {
    // Arrange
    const resign = vi.fn();
    mockHandler({ state: gameState("in_progress"), canResign: true, resign });
    render(<LiveGame game={game()} session={session} />);

    // Act
    await userEvent.click(
      within(screen.getByRole("toolbar")).getByRole("button", {
        name: "Resign",
      }),
    );

    // Assert
    expect(resign).toHaveBeenCalledOnce();
  });

  describe("board", () => {
    it("shows the board once the state has loaded", () => {
      // Arrange
      mockHandler({ state: gameState("in_progress") });

      // Act
      render(<LiveGame game={game()} session={session} />);

      // Assert
      expect(screen.getByText("Board")).toBeInTheDocument();
    });

    it("shows the board with a loading message while the state loads", () => {
      // Arrange
      mockHandler({ state: undefined });

      // Act
      render(<LiveGame game={game()} session={session} />);

      // Assert
      expect(screen.getByText("Board")).toBeInTheDocument();
      expect(screen.getByText(/loading game/i)).toBeInTheDocument();
    });

    it("hides the loading message once the state has loaded", () => {
      // Arrange
      mockHandler({ state: gameState("in_progress") });

      // Act
      render(<LiveGame game={game()} session={session} />);

      // Assert
      expect(screen.queryByText(/loading game/i)).not.toBeInTheDocument();
    });
  });

  describe("game over menu", () => {
    it("shows the game over menu when the game is completed", () => {
      // Arrange
      mockHandler({ state: gameState("completed") });

      // Act
      render(<LiveGame game={game()} session={session} />);

      // Assert
      expect(screen.getByText("Game over")).toBeInTheDocument();
    });

    it("doesn't show the game over menu while the game is in progress", () => {
      // Arrange
      mockHandler({ state: gameState("in_progress") });

      // Act
      render(<LiveGame game={game()} session={session} />);

      // Assert
      expect(screen.queryByText("Game over")).not.toBeInTheDocument();
    });
  });

  describe("connection menu", () => {
    it.each<ConnectionStatus>(["reconnecting", "disconnected"])(
      "shows the connection menu when %s",
      (connectionStatus) => {
        // Arrange
        mockHandler({ state: gameState("in_progress"), connectionStatus });

        // Act
        render(<LiveGame game={game()} session={session} />);

        // Assert
        expect(screen.getByText("Connection menu")).toBeInTheDocument();
      },
    );

    it.each<ConnectionStatus>(["connecting", "connected"])(
      "doesn't show the connection menu when %s",
      (connectionStatus) => {
        // Arrange
        mockHandler({ state: gameState("in_progress"), connectionStatus });

        // Act
        render(<LiveGame game={game()} session={session} />);

        // Assert
        expect(screen.queryByText("Connection menu")).not.toBeInTheDocument();
      },
    );
  });
});

// Resign
// only shows button when player can resign
