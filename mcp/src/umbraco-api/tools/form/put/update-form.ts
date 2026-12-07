import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { updateFormParams, updateFormBody, updateFormResponse } from "../../../api/generated/uformkitApi.zod.js";
import { TEMPLATE_SYNTAX } from "../template-syntax.js";

const inputSchema = {
  ...updateFormParams.shape,
  ...updateFormBody.shape,
  publish: updateFormBody.shape.publish.optional().describe("Publish after saving so the change goes live. Default false."),
};
const outputSchema = updateFormResponse;

const updateFormTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "update-form",
  description:
    "Updates a UFormKit form. Only the values you send change: omit (or send null for) anything to keep it, " +
    "send an empty string to clear a text value, and settings.clearRedirectToPage=true to remove the redirect page. " +
    "Changes stay unpublished unless publish is true. " +
    TEMPLATE_SYNTAX,
  inputSchema,
  outputSchema,
  slices: ["update"],
  annotations: { destructiveHint: false, idempotentHint: true },
  handler: async ({ id, publish, ...body }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["updateForm"]>, UFormKitApiClient>(
      (client) => client.updateForm(id, { ...body, publish: publish ?? false }, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(updateFormTool);
