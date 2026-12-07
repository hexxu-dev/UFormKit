import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { validateFormParams, validateFormResponse } from "../../../api/generated/uformkitApi.zod.js";

const inputSchema = validateFormParams.shape;
const outputSchema = validateFormResponse;

const validateFormTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "validate-form",
  description:
    "Checks a saved UFormKit form for problems: tags without names, duplicate field names, a missing submit button, " +
    "empty required mail settings, and mail tags like [your-phone] that match no field (they would be emailed as literal text). " +
    "Returns issues with severity error, warning or info.",
  inputSchema,
  outputSchema,
  slices: ["read"],
  annotations: { readOnlyHint: true },
  handler: async ({ id }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["validateForm"]>, UFormKitApiClient>(
      (client) => client.validateForm(id, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(validateFormTool);
