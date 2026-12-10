import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z, type ZodRawShape } from "zod";
import { withAutoCadConnection } from "../utils/ConnectionManager.js";

export const pointSchema = z.object({
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
});

/**
 * For commands that wait on the AutoCAD user (a modal window). A response that arrives
 * after the timeout is dropped even though the drawing has changed, so this must be long.
 */
export const INTERACTIVE_TIMEOUT_MS = 10 * 60_000;

export async function callAutoCad(
  method: string,
  params?: unknown,
  timeoutMs?: number,
): Promise<{ content: [{ type: "text"; text: string }]; isError?: boolean }> {
  try {
    const result = await withAutoCadConnection(method, params, timeoutMs);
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
  options: { timeoutMs?: number } = {},
): void {
  if (!inputSchema) {
    // Without an input schema the SDK calls the handler with only its `extra` object
    // (request id, session, auth info). That must not be sent to AutoCAD as params.
    server.registerTool(name, { description }, async () =>
      callAutoCad(method, undefined, options.timeoutMs),
    );
    return;
  }

  server.registerTool(name, { description, inputSchema: z.object(inputSchema) }, async (input) =>
    callAutoCad(method, input, options.timeoutMs),
  );
}
