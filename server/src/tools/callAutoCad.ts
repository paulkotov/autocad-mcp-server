import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z, type ZodRawShape } from "zod";
import { withAutoCadConnection } from "../utils/ConnectionManager.js";

export const pointSchema = z.object({
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
});

export async function callAutoCad(
  method: string,
  params?: unknown,
): Promise<{ content: [{ type: "text"; text: string }]; isError?: boolean }> {
  try {
    const result = await withAutoCadConnection(method, params);
    return { content: [{ type: "text", text: JSON.stringify(result, null, 2) }] };
  } catch (error) {
    const message = error instanceof Error ? error.message : String(error);
    return { isError: true, content: [{ type: "text", text: message }] };
  }
}

export function registerJsonTool(
  server: McpServer,
  name: string,
  description: string,
  method: string,
  inputSchema?: ZodRawShape,
): void {
  const config = inputSchema
    ? { description, inputSchema: z.object(inputSchema) }
    : { description };
  server.registerTool(name, config, async (input) => callAutoCad(method, input));
}
