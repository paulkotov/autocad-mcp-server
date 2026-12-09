import type { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { INTERACTIVE_TIMEOUT_MS, pointSchema, registerJsonTool } from "../callAutoCad.js";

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
    "create-polyline",
    "Create an LWPolyline in the current AutoCAD space. A closed contour starts at the lower-left corner and runs clockwise: up the left side, across the top, down the right side, and back along the bottom.",
    "autocad.createPolyline",
    {
      points: z.array(pointSchema).min(2),
      closed: z.boolean().optional(),
      layer: z.string().optional(),
    },
  );
  registerJsonTool(
    server,
    "create-rectangle",
    "Create a closed axis-aligned rectangular LWPolyline from the lower-left origin. Width runs along +X, height along +Y, and vertices run clockwise starting upward.",
    "autocad.createRectangle",
    {
      origin: pointSchema,
      width: z.number().positive(),
      height: z.number().positive(),
      layer: z.string().optional(),
    },
  );
  registerJsonTool(
    server,
    "create-block",
    "Create or redefine a block named by its text label. The block contains the polyline and that text centered on the polyline bounds, and one reference is inserted at the contour's lower-left corner.",
    "autocad.createBlock",
    {
      points: z.array(pointSchema).min(2),
      closed: z.boolean().optional(),
      text: z.string().min(1),
      height: z.number().positive(),
      layer: z.string().optional(),
    },
  );
  registerJsonTool(
    server,
    "replace-entity",
    "Replace an entity with a copy of another entity. Blocks until AutoCAD shows a modal window where the user chooses only that object or every object of the same type and layer (for block references: the same block name), and an alignment point: lower-left, lower-right, upper-left, upper-right, or center. The sample entity is not deleted.",
    "autocad.replaceEntity",
    {
      sourceHandle: z.string(),
      replacementHandle: z.string(),
    },
    { timeoutMs: INTERACTIVE_TIMEOUT_MS },
  );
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
