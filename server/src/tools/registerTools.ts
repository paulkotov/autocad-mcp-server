import type { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { registerTools as registerCoreTools } from "./core/index.js";
import { registerTools as registerReadTools } from "./read/index.js";
import { registerTools as registerWriteTools } from "./write/index.js";

export function registerTools(server: McpServer): void {
  registerCoreTools(server);
  registerReadTools(server);
  registerWriteTools(server);
}
