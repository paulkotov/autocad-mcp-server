import type { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { pointSchema, registerJsonTool } from "../callAutoCad.js";

export function registerTools(server: McpServer): void {
  registerJsonTool(server, "create-line", "Create a line in the current AutoCAD space", "autocad.createLine", {
    start: pointSchema,
    end: pointSchema,
    layer: z.string().optional(),
  });
  registerJsonTool(
    server,
    "create-circle",
    "Create a circle in the current AutoCAD space",
    "autocad.createCircle",
    {
      center: pointSchema,
      radius: z.number(),
      layer: z.string().optional(),
    },
  );
  registerJsonTool(server, "create-text", "Create single-line text in the current AutoCAD space", "autocad.createText", {
    position: pointSchema,
    text: z.string(),
    height: z.number(),
    layer: z.string().optional(),
  });
  registerJsonTool(
    server,
    "set-entity-properties",
    "Change layer, ACI color, or linetype of an AutoCAD entity by handle",
    "autocad.setEntityProperties",
    {
      handle: z.string(),
      layer: z.string().optional(),
      colorIndex: z.number().optional(),
      linetype: z.string().optional(),
    },
  );
  console.error("Tool group registered: write");
}
