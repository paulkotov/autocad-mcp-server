import type { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { registerJsonTool } from "../callAutoCad.js";

export function registerTools(server: McpServer): void {
  registerJsonTool(
    server,
    "get-document-info",
    "Get the active AutoCAD drawing name, path, units, and current space",
    "autocad.getDocumentInfo",
  );
  registerJsonTool(server, "get-layers", "List layers in the active AutoCAD drawing", "autocad.getLayers");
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
  console.error("Tool group registered: read");
}
