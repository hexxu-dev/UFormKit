/**
 * Tool Mode Registry
 *
 * Modes group collections so users can enable them together, e.g.
 * UMBRACO_TOOL_MODES=uformkit. This is the single source of truth for modes.
 */

import type { ToolModeDefinition } from "@umbraco-cms/mcp-server-sdk";

export const toolModes: ToolModeDefinition[] = [
  {
    name: "uformkit",
    displayName: "UFormKit",
    description: "UFormKit forms and their submissions",
    collections: ["form", "submission"],
  },
  {
    name: "uformkit-forms",
    displayName: "UFormKit Forms",
    description: "UFormKit forms only: templates, mail settings, validation, publishing",
    collections: ["form"],
  },
  {
    name: "uformkit-submissions",
    displayName: "UFormKit Submissions",
    description: "Stored UFormKit submissions: listing, export, deletion",
    collections: ["submission"],
  },
];

export const allModes: ToolModeDefinition[] = [...toolModes];

export const allModeNames: readonly string[] = toolModes.map((m) => m.name);

export type ToolModeName = (typeof allModeNames)[number];
