import {
  withStandardDecorators,
  executeVoidApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { deleteSubmissionParams } from "../../../api/generated/uformkitApi.zod.js";

const inputSchema = deleteSubmissionParams.shape;

const deleteFormSubmissionTool: ToolDefinition<typeof inputSchema> = {
  name: "delete-form-submission",
  description:
    "Deletes one UFormKit form submission by moving it to the Umbraco recycle bin (it can be restored from there until the bin is emptied).",
  inputSchema,
  slices: ["delete"],
  annotations: { destructiveHint: true, idempotentHint: false },
  handler: async ({ id }) =>
    executeVoidApiCall<UFormKitApiClient>((client) => client.deleteSubmission(id, CAPTURE_RAW_HTTP_RESPONSE)),
};

export default withStandardDecorators(deleteFormSubmissionTool);
