import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { getFormsQueryParams, getFormsResponse } from "../../../api/generated/uformkitApi.zod.js";

const inputSchema = {
  ...getFormsQueryParams.shape,
  skip: getFormsQueryParams.shape.skip.describe("Items to skip. Must be a multiple of take."),
  take: getFormsQueryParams.shape.take.describe("Page size, 1-1000."),
  folderId: getFormsQueryParams.shape.folderId.describe("Only forms in this UForm Kit folder."),
  filter: getFormsQueryParams.shape.filter.describe("Only forms whose name contains this text."),
};
const outputSchema = getFormsResponse;

const listFormsTool: ToolDefinition<typeof inputSchema, typeof outputSchema> = {
  name: "list-forms",
  description:
    "Lists UFormKit contact forms, ordered by name, with id, folder, publish state and submission count. " +
    "Use get-form for a form's template and settings.",
  inputSchema,
  outputSchema,
  slices: ["list"],
  annotations: { readOnlyHint: true },
  handler: async ({ skip, take, folderId, filter }) =>
    executeGetApiCall<ReturnType<UFormKitApiClient["getForms"]>, UFormKitApiClient>(
      (client) => client.getForms({ skip, take, folderId, filter }, CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(listFormsTool);
