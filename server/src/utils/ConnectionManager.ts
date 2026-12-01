import { randomUUID } from "crypto";
import { WebSocketServer, WebSocket, type AddressInfo } from "ws";

interface DataExchangeError {
  code: number;
  message: string;
}

interface DataExchangeResponse {
  jsonrpc: "2.0";
  id: string | number | null;
  result?: unknown;
  error?: DataExchangeError;
}

/**
 * Longer than the connector's ExecutionTimeoutMs (60 s by default), which limits how long a
 * call may wait to start in AutoCAD. AutoCAD then answers with its own timeout error before
 * this one fires, instead of starting a command whose result Node has already given up on.
 */
const DEFAULT_TIMEOUT_MS = 90_000;

interface PendingRequest {
  resolve: (value: unknown) => void;
  reject: (reason: Error) => void;
  timer: NodeJS.Timeout;
}

/**
 * Hosts the WebSocket server the AutoCAD add-in connects to.
 * Node sends JSON-RPC requests; AutoCAD answers with the same id.
 */
export class AutoCadConnectionManager {
  private wss?: WebSocketServer;
  private socket?: WebSocket;
  private readonly pending = new Map<string, PendingRequest>();

  get isConnected(): boolean {
    return this.socket?.readyState === WebSocket.OPEN;
  }

  get pendingCount(): number {
    return this.pending.size;
  }

  start(port = 8081): Promise<number> {
    if (this.wss) {
      const address = this.wss.address() as AddressInfo;
      return Promise.resolve(address.port);
    }

    return new Promise((resolve, reject) => {
      const wss = new WebSocketServer({ host: "127.0.0.1", port });
      let settled = false;

      const fail = (error: Error) => {
        if (settled) {
          return;
        }
        settled = true;
        wss.close();
        reject(error);
      };

      wss.on("error", (err: NodeJS.ErrnoException) => {
        if (!settled && err.code === "EADDRINUSE") {
          fail(
            new Error(
              `Port ${port} is already in use. Stop the other autocad-mcp-server process, then start this one again.`,
            ),
          );
          return;
        }

        if (!settled) {
          fail(err);
          return;
        }

        console.error("AutoCAD WS server error:", err.message);
      });

      wss.on("listening", () => {
        if (settled) {
          return;
        }
        settled = true;
        this.wss = wss;
        wss.on("connection", (next) => this.accept(next));
        const address = wss.address() as AddressInfo;
        console.error(`AutoCAD WS server listening on ws://127.0.0.1:${address.port}`);
        resolve(address.port);
      });
    });
  }

  async close(): Promise<void> {
    this.rejectAll(new Error("AutoCAD disconnected."));
    const socket = this.socket;
    this.socket = undefined;
    socket?.close();
    const wss = this.wss;
    this.wss = undefined;
    if (!wss) {
      return;
    }
    await new Promise<void>((resolve) => wss.close(() => resolve()));
  }

  send<T = unknown>(method: string, params?: unknown, timeoutMs = DEFAULT_TIMEOUT_MS): Promise<T> {
    return new Promise<T>((resolve, reject) => {
      if (!this.socket || this.socket.readyState !== WebSocket.OPEN) {
        reject(new Error("AutoCAD is not connected."));
        return;
      }

      const id = randomUUID();
      const timer = setTimeout(() => {
        this.pending.delete(id);
        reject(new Error(`AutoCAD request '${method}' timed out after ${timeoutMs} ms.`));
      }, timeoutMs);

      this.pending.set(id, {
        resolve: resolve as (value: unknown) => void,
        reject,
        timer,
      });

      const payload: { jsonrpc: "2.0"; id: string; method: string; params?: unknown } = {
        jsonrpc: "2.0",
        id,
        method,
      };
      if (params !== undefined) {
        payload.params = params;
      }
      this.socket.send(JSON.stringify(payload));
    });
  }

  private accept(next: WebSocket): void {
    const previous = this.socket;
    this.socket = next;
    if (previous && previous !== next) {
      this.rejectAll(new Error("AutoCAD disconnected."));
      previous.close();
    }

    console.error("AutoCAD add-in connected.");
    next.on("message", (data) => this.onMessage(data.toString()));
    next.on("close", () => {
      console.error("AutoCAD add-in disconnected.");
      if (this.socket !== next) {
        return;
      }
      this.socket = undefined;
      this.rejectAll(new Error("AutoCAD disconnected."));
    });
    next.on("error", (err) => console.error("AutoCAD WS error:", err.message));
  }

  private onMessage(raw: string): void {
    let response: DataExchangeResponse;
    try {
      response = JSON.parse(raw) as DataExchangeResponse;
    } catch {
      console.error("Received non-JSON message from AutoCAD:", raw);
      return;
    }

    const id = response.id;
    if (id === null || id === undefined) {
      return;
    }

    const waiting = this.pending.get(String(id));
    if (!waiting) {
      return;
    }

    this.pending.delete(String(id));
    clearTimeout(waiting.timer);
    if (response.error) {
      waiting.reject(new Error(`AutoCAD error ${response.error.code}: ${response.error.message}`));
    } else {
      waiting.resolve(response.result);
    }
  }

  private rejectAll(error: Error): void {
    for (const [id, waiting] of this.pending) {
      clearTimeout(waiting.timer);
      waiting.reject(error);
      this.pending.delete(id);
    }
  }
}

export const connectionManager = new AutoCadConnectionManager();

export async function withAutoCadConnection<T = unknown>(
  method: string,
  params?: unknown,
  timeoutMs?: number,
): Promise<T> {
  return connectionManager.send<T>(method, params, timeoutMs);
}
