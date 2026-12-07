import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import { z } from "zod";
import type { UFormKitApiClient } from "../../api-client.js";
import {
  purgeSubmissionsParams,
  purgeSubmissionsBody,
  purgeSubmissionsResponse,
} from "../../../api/generated/uformkitApi.zod.js";

// An explicit offset (or Z) is required: a date without one would be read in the server's time zone.
const utcDateTime = z.iso.datetime({ offset: true });

const inputSchema = {
  ...purgeSubmissionsParams.shape,
  olderThan: utcDateTime.describe("Delete submissions stored before this ISO 8601 date-time with an offset, for example 2026-01-31T00:00:00Z."),
  dryRun: purgeSubmissionsBody.shape.dryRun.describe(
    "true: only count what would be deleted. Run with true first and confirm the count with the user before running with false."
  ),
};
const outputSchema = purgeSubmissionsResponse;

const purgeFormSubmissionsTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "purge-form-submissions",
  description:
    "Deletes every submission of a UFormKit form stored before a given date by moving them to the Umbraco recycle bin, " +
    "for example to apply a data-retention period. Returns how many were (or, with dryRun, would be) deleted.",
  inputSchema,
  outputSchema,
  slices: ["delete"],
  annotations: { destructiveHint: true, idempotentHint: true },
  handler: async ({ formId, olderThan, dryRun }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["purgeSubmissions"]>, UFormKitApiClient>(
      (client) => client.purgeSubmissions(formId, { olderThan, dryRun }, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(purgeFormSubmissionsTool);
