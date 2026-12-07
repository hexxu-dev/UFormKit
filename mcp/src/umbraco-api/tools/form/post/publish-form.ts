import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { publishFormParams, publishFormResponse } from "../../../api/generated/uformkitApi.zod.js";

const inputSchema = publishFormParams.shape;
const outputSchema = publishFormResponse;

const publishFormTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "publish-form",
  description:
    "Publishes a UFormKit form so its saved changes go live on the site. " +
    "Fails with the list of missing required properties (to, from, subject, message body, template) if any are empty.",
  inputSchema,
  outputSchema,
  slices: ["publish"],
  annotations: { destructiveHint: false, idempotentHint: true },
  handler: async ({ id }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["publishForm"]>, UFormKitApiClient>(
      (client) => client.publishForm(id, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(publishFormTool);
