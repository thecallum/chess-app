import { HubConnectionBuilder } from "@microsoft/signalr";
import type { Colour, GameStatus } from "~/lib/api";
import type { MoveIntent } from "../components/chess-board";
import { toLongNotation } from "./long-notation";

export type DrawOffer = {
  offeredBy: Colour;
  status: "offered" | "rejected" | "withdrawn";
};

export type GameStateMessage = {
  gameId: string;
  status: GameStatus;
  gameState: string;
  currentMove: number;
  whiteTimeRemainingMs: number;
  blackTimeRemainingMs: number;
  lastMoveAt: string | null;
  result: string | null;
  winner: Colour | null;
  drawOffer: DrawOffer | null;
};

export type ConnectionStatus =
  "connecting" | "connected" | "reconnecting" | "disconnected";

export type GameConnection = {
  start(): Promise<void>;
  stop(): Promise<void>;
  sendMove(currentMove: number, intent: MoveIntent): Promise<void>;
  confirmGameEnd(): Promise<void>;
  resign(): Promise<void>;
  abortGame(): Promise<void>;
  offerDraw(): Promise<void>;
  acceptDraw(): Promise<void>;
  rejectDraw(): Promise<void>;
  withdrawDraw(): Promise<void>;
  onGameState(handler: (state: GameStateMessage) => void): void;
  onStatusChange(handler: (status: ConnectionStatus) => void): void;
};

export function createGameConnection(gameId: string): GameConnection {
  const connection = new HubConnectionBuilder()
    .withUrl("/api/hubs/game")
    .withAutomaticReconnect()
    .build();
  connection.serverTimeoutInMilliseconds = 10_000;

  const joinGame = () => connection.invoke("ConnectToGame", gameId);

  connection.onreconnected(() => {
    joinGame().catch(console.error);
  });

  return {
    async start() {
      await connection.start();
      joinGame().catch(console.error);
    },
    stop: () => connection.stop(),
    async sendMove(currentMove, intent) {
      await connection.invoke(
        "SendMove",
        gameId,
        currentMove,
        toLongNotation(intent),
      );
    },
    resign: () => connection.invoke("Resign", gameId),
    abortGame: () => connection.invoke("AbortGame", gameId),
    offerDraw: () => connection.invoke("OfferDraw", gameId),
    acceptDraw: () => connection.invoke("AcceptDraw", gameId),
    rejectDraw: () => connection.invoke("RejectDraw", gameId),
    withdrawDraw: () => connection.invoke("WithdrawDraw", gameId),
    async confirmGameEnd() {
      await connection.invoke("ConfirmGameEnd", gameId);
    },
    onGameState(handler) {
      connection.on("GameState", (next: GameStateMessage) => {
        if (next.gameId === gameId) handler(next);
      });
    },
    onStatusChange(handler) {
      connection.onreconnecting(() => handler("reconnecting"));
      connection.onreconnected(() => handler("connected"));
      connection.onclose(() => handler("disconnected"));
    },
  };
}
