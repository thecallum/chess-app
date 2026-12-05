import { HubConnectionBuilder } from "@microsoft/signalr";

export type QueueUpdatedMessage = { playersWaiting: number };
export type MatchFoundMessage = { gameId: string };

export type QueueConnection = {
  start(): Promise<void>;
  stop(): Promise<void>;
  joinQueue(): Promise<void>;
  leaveQueue(): Promise<void>;
  onQueueUpdated(handler: (message: QueueUpdatedMessage) => void): void;
  onMatchFound(handler: (message: MatchFoundMessage) => void): void;
  onClose(handler: () => void): void;
};

// No automatic reconnect: the server removes a player from the queue when their connection
// closes, so a dropped connection means they have left the queue.
export function createQueueConnection(): QueueConnection {
  const connection = new HubConnectionBuilder()
    .withUrl("/api/hubs/queue")
    .build();
  connection.serverTimeoutInMilliseconds = 10_000;

  return {
    start: () => connection.start(),
    stop: () => connection.stop(),
    joinQueue: () => connection.invoke("JoinQueue"),
    leaveQueue: () => connection.invoke("LeaveQueue"),
    onQueueUpdated(handler) {
      connection.on("QueueUpdated", handler);
    },
    onMatchFound(handler) {
      connection.on("MatchFound", handler);
    },
    onClose(handler) {
      connection.onclose(handler);
    },
  };
}
