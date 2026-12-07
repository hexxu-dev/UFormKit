/**
 * Tool Slice Registry
 *
 * Slices categorise tools by operation so users can filter them, e.g.
 * UMBRACO_INCLUDE_SLICES=read,list. Single source of truth for slice names.
 */

import { baseSliceNames } from "@umbraco-cms/mcp-server-sdk";

export const toolSliceNames = [
  // create, read, update, delete, list
  ...baseSliceNames,
  "publish",
] as const;

export type ToolSliceName = (typeof toolSliceNames)[number];

/** All valid slice names including the 'other' catch-all for tools without slices. */
export const allSliceNames: readonly string[] = [...toolSliceNames, "other"];

export type ExtendedSliceName = ToolSliceName | "other";
