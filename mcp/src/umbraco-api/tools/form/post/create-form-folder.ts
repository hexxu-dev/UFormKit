import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { createFolderBody, createFolderResponse } from "../../../api/generated/uformkitApi.zod.js";

const inputSchema = createFolderBody.shape;
const outputSchema = createFolderResponse;

const createFormFolderTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "create-form-folder",
  description:
    "Creates and publishes a UForm Kit folder at the root of the content tree. Forms must live in such a folder; " +
    "create one only when list-form-folders returns none or the user asks for a new one.",
  inputSchema,
  outputSchema,
  slices: ["create"],
  annotations: { destructiveHint: false, idempotentHint: false },
  handler: async ({ name }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["createFolder"]>, UFormKitApiClient>(
      (client) => client.createFolder({ name }, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(createFormFolderTool);
