import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { getSubmissionParams, getSubmissionResponse } from "../../../api/generated/uformkitApi.zod.js";

const inputSchema = getSubmissionParams.shape;
const outputSchema = getSubmissionResponse;

const getFormSubmissionTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "get-form-submission",
  description: "Gets one stored UFormKit form submission by id, with the form it belongs to and the email body that was sent.",
  inputSchema,
  outputSchema,
  slices: ["read"],
  annotations: { readOnlyHint: true },
  handler: async ({ id }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["getSubmission"]>, UFormKitApiClient>(
      (client) => client.getSubmission(id, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(getFormSubmissionTool);
