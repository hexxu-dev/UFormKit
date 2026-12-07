import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import { z } from "zod";
import type { UFormKitApiClient } from "../../api-client.js";
import {
  getSubmissionsParams,
  getSubmissionsQueryParams,
  getSubmissionsResponse,
} from "../../../api/generated/uformkitApi.zod.js";

// An explicit offset (or Z) is required: a date without one would be read in the server's time zone.
const utcDateTime = z.iso.datetime({ offset: true });

const inputSchema = {
  ...getSubmissionsParams.shape,
  ...getSubmissionsQueryParams.shape,
  skip: getSubmissionsQueryParams.shape.skip.describe("Items to skip. Must be a multiple of take."),
  take: getSubmissionsQueryParams.shape.take.describe("Page size, 1-1000."),
  from: utcDateTime.optional().describe("Only submissions stored at or after this ISO 8601 date-time with an offset, for example 2026-01-31T00:00:00Z."),
  to: utcDateTime.optional().describe("Only submissions stored at or before this ISO 8601 date-time with an offset, for example 2026-01-31T00:00:00Z."),
};
const outputSchema = getSubmissionsResponse;

const listFormSubmissionsTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "list-form-submissions",
  description:
    "Lists the stored submissions of a UFormKit form, newest first. Each submission is the email body that was sent " +
    "(messageText is plain text). Forms with doNotStoreData or demoMode on store none.",
  inputSchema,
  outputSchema,
  slices: ["list"],
  annotations: { readOnlyHint: true },
  handler: async ({ formId, skip, take, from, to }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["getSubmissions"]>, UFormKitApiClient>(
      (client) => client.getSubmissions(formId, { skip, take, from, to }, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(listFormSubmissionsTool);
