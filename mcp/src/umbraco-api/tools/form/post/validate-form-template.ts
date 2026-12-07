import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { validateTemplateBody, validateTemplateResponse } from "../../../api/generated/uformkitApi.zod.js";
import { TEMPLATE_SYNTAX } from "../template-syntax.js";

const inputSchema = validateTemplateBody.shape;
const outputSchema = validateTemplateResponse;

const validateFormTemplateTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "validate-form-template",
  description:
    "Checks a draft UFormKit form template, and optionally its mail settings, without saving anything. " +
    "Use it before create-form or update-form when writing or changing a template. " +
    TEMPLATE_SYNTAX,
  inputSchema,
  outputSchema,
  slices: ["read"],
  annotations: { readOnlyHint: true },
  handler: async ({ template, mail }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["validateTemplate"]>, UFormKitApiClient>(
      (client) => client.validateTemplate({ template, mail }, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(validateFormTemplateTool);
