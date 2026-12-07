import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { getFormParams, getFormResponse } from "../../../api/generated/uformkitApi.zod.js";

const inputSchema = getFormParams.shape;
const outputSchema = getFormResponse;

const getFormTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "get-form",
  description:
    "Gets a UFormKit form: its template (HTML with form tags such as [text* your-name]), the fields parsed from it, " +
    "mail settings (to, from, subject, body with [field] mail tags), visitor messages, spam protection settings, " +
    "and the Razor snippet that renders it on a page.",
  inputSchema,
  outputSchema,
  slices: ["read"],
  annotations: { readOnlyHint: true },
  handler: async ({ id }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["getForm"]>, UFormKitApiClient>(
      (client) => client.getForm(id, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(getFormTool);
