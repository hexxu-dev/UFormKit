/**
 * Tool Collections Export
 *
 * Entry point for in-process chaining: another MCP server (for example an
 * orchestrator such as Umbrella) can load these collections without spawning
 * this server as a process.
 *
 * @example
 * ```typescript
 * import { collections, allModes, allModeNames, allSliceNames, createApiClient } from "@hexxu/uformkit-mcp/collections";
 * ```
 */

import formCollection from "./umbraco-api/tools/form/index.js";
import submissionCollection from "./umbraco-api/tools/submission/index.js";

export const collections = [formCollection, submissionCollection];

export { allModes, allModeNames } from "./config/mode-registry.js";
export { allSliceNames } from "./config/slice-registry.js";

/** The Orval API client factory the tools expect, for hosts that bind it per call. */
export { getUFormKitManagementAPI as createApiClient } from "./umbraco-api/api/generated/uformkitApi.js";
