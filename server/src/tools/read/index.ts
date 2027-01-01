import type { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { pointSchema, registerJsonTool } from "../callAutoCad.js";

export function registerTools(server: McpServer): void {
  registerJsonTool(
    server,
    "get-document-info",
    "Get the active AutoCAD drawing name, path, units, and current space",
    "autocad.getDocumentInfo",
  );
  registerJsonTool(
    server,
    "get-layers",
    "List layers in the active AutoCAD drawing",
    "autocad.getLayers",
  );
  registerJsonTool(
    server,
    "get-entity-summary",
    "Count entities by DXF name in the current AutoCAD space",
    "autocad.getEntitySummary",
  );
  registerJsonTool(
    server,
    "get-selection",
    "Read the current pickfirst selection in AutoCAD without prompting",
    "autocad.getSelection",
  );
  registerJsonTool(
    server,
    "get-layouts",
    "List model space and paper layouts in tab order with plot settings (paper size in mm, margins, rotation, scale) and viewports. Each viewport has paperToModel and modelToPaper 4x4 row-major matrices and its frame in model coordinates, to map a point on a printed sheet to the model.",
    "autocad.getLayouts",
  );
  registerJsonTool(
    server,
    "query-entities",
    "Find entities and return handle, DXF name, layer, layout, bounds, text, and block name. Filters combine with AND. layout: a layout name, 'Model', or '*' for all; default is the current space. textContains matches text, mtext, dimension text, multileader text, and block attribute values, ignoring case and dash or whitespace differences. Paged: follow nextOffset.",
    "autocad.queryEntities",
    {
      layout: z.string().optional(),
      types: z
        .array(z.string())
        .optional()
        .describe("DXF names, e.g. TEXT, MTEXT, INSERT, DIMENSION"),
      layers: z.array(z.string()).optional(),
      bounds: z
        .object({ min: pointSchema, max: pointSchema })
        .optional()
        .describe("Entities whose extents touch this XY rectangle, in the layout's coordinates"),
      textContains: z.string().optional(),
      limit: z.number().int().min(1).max(1000).optional(),
      offset: z.number().int().min(0).optional(),
    },
  );
  registerJsonTool(
    server,
    "get-entity",
    "Read one entity by handle with its type-specific properties: geometry, text and raw MText contents, dimension measurement, override, and definition points, block name, attributes with their handles, dynamic properties, or viewport transform. owner tells whether it lies in a layout or inside a block definition.",
    "autocad.getEntity",
    { handle: z.string() },
  );
  registerJsonTool(
    server,
    "find-text",
    "Search visible text in the drawing: text, mtext, block attributes, dimension text, and multileaders, including text inside block definitions up to 5 levels deep. Comparison ignores case unless matchCase, and treats all dash and minus signs as '-' and runs of whitespace as one space. match: contains (default), wholeWord, or exact. Default layout is '*' (all). position is in the layout's coordinates. inBlockDefinition: true means editing that handle changes every reference of the block.",
    "autocad.findText",
    {
      query: z.string(),
      match: z.enum(["contains", "wholeWord", "exact"]).optional(),
      matchCase: z.boolean().optional(),
      layout: z.string().optional(),
      includeBlockContents: z.boolean().optional(),
      limit: z.number().int().min(1).max(1000).optional(),
    },
  );
  console.error("Tool group registered: read");
}
