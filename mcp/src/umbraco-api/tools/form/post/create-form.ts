import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { createFormBody, createFormResponse } from "../../../api/generated/uformkitApi.zod.js";
import { TEMPLATE_SYNTAX } from "../template-syntax.js";

const inputSchema = {
  ...createFormBody.shape,
  folderId: createFormBody.shape.folderId.describe(
    "UForm Kit folder to create the form in (see list-form-folders). Optional when the site has exactly one folder."
  ),
  template: createFormBody.shape.template.describe(
    "Form template. Omit to use the starter template (name, email, subject, message, submit) together with matching mail settings."
  ),
  publish: createFormBody.shape.publish.optional().describe("Publish the form straight away so it can be rendered. Default false."),
};
const outputSchema = createFormResponse;

const createFormTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "create-form",
  description:
    "Creates a UFormKit contact form. Omitted messages get the same defaults as a form created in the backoffice. " +
    "Set mail.to (recipients) and usually mail.from; to send the form, publish it, then render it with the returned renderSnippet. " +
    "Run validate-form-template first when writing a custom template. " +
    TEMPLATE_SYNTAX,
  inputSchema,
  outputSchema,
  slices: ["create"],
  annotations: { destructiveHint: false, idempotentHint: false },
  handler: async ({ publish, ...body }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["createForm"]>, UFormKitApiClient>(
      (client) => client.createForm({ ...body, publish: publish ?? false }, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(createFormTool);
