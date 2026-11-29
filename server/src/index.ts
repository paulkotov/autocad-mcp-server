import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { StdioServerTransport } from "@modelcontextprotocol/sdk/server/stdio.js";
import { registerTools } from "./tools/registerTools.js";
import { connectionManager } from "./utils/ConnectionManager.js";
import { clearPidLock, releaseStaleServer, writePidLock } from "./utils/stalePort.js";

const server = new McpServer({
  name: "autocad-mcp-server",
  version: "1.0.0",
});

const AUTOCAD_WS_PORT = Number(process.env.AUTOCAD_WS_PORT ?? 8081);

function isPortInUse(error: unknown): boolean {
  return error instanceof Error && error.message.includes("already in use");
}

function delay(ms: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

function exitWhenClientDisconnects(port: number): void {
  let stopped = false;
  const shutdown = () => {
    if (stopped) {
      return;
    }
    stopped = true;
    clearPidLock(port);
    process.exit(0);
  };

  if (process.stdin.readableEnded || process.stdin.destroyed) {
    shutdown();
    return;
  }

  process.stdin.on("end", shutdown);
  process.stdin.on("close", shutdown);
  process.on("SIGINT", shutdown);
  process.on("SIGTERM", shutdown);
}

async function bindAutoCadPort(port: number): Promise<void> {
  const deadline = Date.now() + 8000;
  let lastError: unknown;
  while (Date.now() <= deadline) {
    try {
      await connectionManager.start(port);
      return;
    } catch (error) {
      lastError = error;
      if (!isPortInUse(error)) {
        throw error;
      }
      const released = await releaseStaleServer(port);
      if (!released) {
        throw error;
      }
      await delay(100);
    }
  }
  throw lastError;
}

async function main() {
  await bindAutoCadPort(AUTOCAD_WS_PORT);
  writePidLock(AUTOCAD_WS_PORT);
  exitWhenClientDisconnects(AUTOCAD_WS_PORT);
  registerTools(server);
  const transport = new StdioServerTransport();
  await server.connect(transport);
  console.error("AutoCAD MCP Server start success");
}

main().catch((error) => {
  console.error("Error starting AutoCAD MCP Server:", error);
  process.exit(1);
});
