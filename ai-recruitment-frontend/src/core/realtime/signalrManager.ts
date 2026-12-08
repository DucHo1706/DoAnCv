import type { HubConnection } from "@microsoft/signalr";

type EventHandler = (...args: any[]) => void;

export interface HubSubscriptionOptions {
  handlers: Record<string, EventHandler>;
  onConnected?: (connection: HubConnection) => Promise<void> | void;
  onReconnected?: (connection: HubConnection) => Promise<void> | void;
}

interface ManagedHubEntry {
  connection: HubConnection | null;
  startPromise: Promise<HubConnection> | null;
  refCount: number;
  reconnectCallbacks: Set<(connection: HubConnection) => Promise<void> | void>;
}

const hubEntries = new Map<string, ManagedHubEntry>();

function buildHubUrl(hubPath: string): string {
  const apiUrl = import.meta.env.VITE_API_URL || "/api";
  const baseUrl = apiUrl.replace(/\/api\/?$/, "");
  const normalizedPath = hubPath.startsWith("/") ? hubPath : `/${hubPath}`;
  return `${baseUrl}${normalizedPath}`;
}

async function ensureStarted(hubPath: string, entry: ManagedHubEntry): Promise<HubConnection> {
  if (entry.connection && entry.connection.state === "Connected") {
    return entry.connection;
  }
  if (entry.startPromise) {
    return entry.startPromise;
  }

  entry.startPromise = (async () => {
    const signalR = await import("@microsoft/signalr");
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(buildHubUrl(hubPath), {
        accessTokenFactory: () => localStorage.getItem("token") || "",
      })
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    connection.onreconnected(() => {
      entry.reconnectCallbacks.forEach((cb) => {
        void Promise.resolve(cb(connection)).catch(() => {});
      });
    });

    entry.connection = connection;
    await connection.start();
    return connection;
  })();

  try {
    return await entry.startPromise;
  } catch (err) {
    entry.startPromise = null;
    entry.connection = null;
    throw err;
  }
}

/**
 * Đăng ký lắng nghe một SignalR Hub dùng chung toàn ứng dụng (tối đa 1 kết nối/hub).
 * Trả về hàm cleanup an toàn với React 19 StrictMode.
 */
export function subscribeToHub(hubPath: string, options: HubSubscriptionOptions): () => void {
  let entry = hubEntries.get(hubPath);
  if (!entry) {
    entry = {
      connection: null,
      startPromise: null,
      refCount: 0,
      reconnectCallbacks: new Set(),
    };
    hubEntries.set(hubPath, entry);
  }

  entry.refCount += 1;
  let disposed = false;
  let attachedConnection: HubConnection | null = null;

  const reconnectCallback = options.onReconnected || options.onConnected;
  if (reconnectCallback) {
    entry.reconnectCallbacks.add(reconnectCallback);
  }

  void ensureStarted(hubPath, entry)
    .then(async (connection) => {
      if (disposed) return;
      attachedConnection = connection;
      Object.entries(options.handlers).forEach(([eventName, handler]) => {
        connection.on(eventName, handler);
      });
      if (options.onConnected) {
        await options.onConnected(connection);
      }
    })
    .catch((err) => {
      if (!disposed) {
        console.warn(`[SignalR] Không thể kết nối ${hubPath}:`, err);
      }
    });

  return () => {
    if (disposed) return;
    disposed = true;

    const currentEntry = hubEntries.get(hubPath);
    if (!currentEntry) return;

    if (reconnectCallback) {
      currentEntry.reconnectCallbacks.delete(reconnectCallback);
    }

    if (attachedConnection) {
      Object.entries(options.handlers).forEach(([eventName, handler]) => {
        attachedConnection?.off(eventName, handler);
      });
    }

    currentEntry.refCount = Math.max(0, currentEntry.refCount - 1);
    if (currentEntry.refCount === 0) {
      const connToStop = currentEntry.connection;
      hubEntries.delete(hubPath);
      if (connToStop) {
        void connToStop.stop().catch(() => {});
      }
    }
  };
}
