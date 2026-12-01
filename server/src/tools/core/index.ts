import type { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerJsonTool } from "../callAutoCad.js";

export function registerTools(server: McpServer): void {
  server.registerTool(
    "say-hello",
    {
      description: "Say hello to the user",
      inputSchema: z.object({
        name: z.string(),
      }),
    },
    async (input) => ({
      content: [{ type: "text", text: `Hello, ${input.name}!` }],
    }),
  );

  registerJsonTool(server, "ping", "Check that AutoCAD is connected and listening", "autocad.ping");
  registerJsonTool(
    server,
    "get-autocad-version",
    "Get the version of the running Autodesk AutoCAD instance",
    "autocad.getVersion",
  );
  console.error("Tool group registered: core");
}
