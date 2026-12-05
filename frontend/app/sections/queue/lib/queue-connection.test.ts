import { beforeEach, describe, expect, it, vi } from "vitest";
import { createQueueConnection } from "./queue-connection";

const signalr = vi.hoisted(() => ({
  withUrl: vi.fn(),
  withAutomaticReconnect: vi.fn(),
  build: vi.fn(),
}));

vi.mock("@microsoft/signalr", () => ({
  HubConnectionBuilder: class {
    withUrl(url: string) {
      signalr.withUrl(url);
      return this;
    }
    withAutomaticReconnect() {
      signalr.withAutomaticReconnect();
      return this;
    }
    build() {
      return signalr.build();
    }
  },
}));

type Handler = (...args: unknown[]) => void;

function createFakeHub() {
  const handlers = new Map<string, Handler[]>();
  const register = (event: string) => (handler: Handler) => {
    handlers.set(event, [...(handlers.get(event) ?? []), handler]);
  };

  const hub = {
    serverTimeoutInMilliseconds: 0,
    start: vi.fn<() => Promise<void>>(() => Promise.resolve()),
    stop: vi.fn<() => Promise<void>>(() => Promise.resolve()),
    invoke: vi.fn<(...args: unknown[]) => Promise<unknown>>(() =>
      Promise.resolve(),
    ),
    on: vi.fn((event: string, handler: Handler) => register(event)(handler)),
    onclose: vi.fn(register("close")),
  };

  return {
    hub,
    emit: (event: string, ...args: unknown[]) =>
      handlers.get(event)?.forEach((handler) => handler(...args)),
  };
}

function setup() {
  const fake = createFakeHub();
  signalr.build.mockReturnValue(fake.hub);
  return { ...fake, connection: createQueueConnection() };
}

describe("createQueueConnection", () => {
  beforeEach(() => {
    vi.resetAllMocks();
  });

  it("configures the hub connection without automatic reconnect", () => {
    // Act
    const { hub } = setup();

    // Assert
    expect(signalr.withUrl).toHaveBeenCalledWith("/api/hubs/queue");
    expect(signalr.withAutomaticReconnect).not.toHaveBeenCalled();
    expect(hub.serverTimeoutInMilliseconds).toBe(10_000);
  });

  it("starts the hub", async () => {
    // Arrange
    const { hub, connection } = setup();

    // Act
    await connection.start();

    // Assert
    expect(hub.start).toHaveBeenCalledTimes(1);
  });

  it("rejects when the hub fails to start", async () => {
    // Arrange
    const { hub, connection } = setup();
    hub.start.mockRejectedValue(new Error("unauthorized"));

    // Act
    const started = connection.start();

    // Assert
    await expect(started).rejects.toThrow("unauthorized");
  });

  it("stops the hub", async () => {
    // Arrange
    const { hub, connection } = setup();

    // Act
    await connection.stop();

    // Assert
    expect(hub.stop).toHaveBeenCalledTimes(1);
  });

  it("invokes JoinQueue", async () => {
    // Arrange
    const { hub, connection } = setup();

    // Act
    await connection.joinQueue();

    // Assert
    expect(hub.invoke).toHaveBeenCalledWith("JoinQueue");
  });

  it("rejects when joining the queue fails", async () => {
    // Arrange
    const { hub, connection } = setup();
    hub.invoke.mockRejectedValue(new Error("already_queued"));

    // Act
    const joined = connection.joinQueue();

    // Assert
    await expect(joined).rejects.toThrow("already_queued");
  });

  it("invokes LeaveQueue", async () => {
    // Arrange
    const { hub, connection } = setup();

    // Act
    await connection.leaveQueue();

    // Assert
    expect(hub.invoke).toHaveBeenCalledWith("LeaveQueue");
  });

  it("passes QueueUpdated messages to the handler", () => {
    // Arrange
    const { emit, connection } = setup();
    const handler = vi.fn();
    connection.onQueueUpdated(handler);

    // Act
    emit("QueueUpdated", { playersWaiting: 3 });

    // Assert
    expect(handler).toHaveBeenCalledWith({ playersWaiting: 3 });
  });

  it("passes MatchFound messages to the handler", () => {
    // Arrange
    const { emit, connection } = setup();
    const handler = vi.fn();
    connection.onMatchFound(handler);

    // Act
    emit("MatchFound", { gameId: "g1" });

    // Assert
    expect(handler).toHaveBeenCalledWith({ gameId: "g1" });
  });

  it("calls the close handler when the connection closes", () => {
    // Arrange
    const { emit, connection } = setup();
    const handler = vi.fn();
    connection.onClose(handler);

    // Act
    emit("close");

    // Assert
    expect(handler).toHaveBeenCalledTimes(1);
  });
});
