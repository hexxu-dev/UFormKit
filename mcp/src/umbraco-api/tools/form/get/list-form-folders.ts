import { z } from "zod";
import {
  withStandardDecorators,
  executeGetItemsApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { getFoldersResponse } from "../../../api/generated/uformkitApi.zod.js";

// MCP output schemas must be objects, so the folder array is returned as { items }.
const outputSchema = z.object({ items: getFoldersResponse });

const listFormFoldersTool: ToolDefinition<undefined, typeof outputSchema> = {
  name: "list-form-folders",
  description:
    "Lists the UForm Kit folders (content nodes of type 'UForm Kit') that forms are created in, with how many forms each holds. " +
    "Pass a folder's id as folderId to create-form when the site has more than one folder.",
  outputSchema,
  slices: ["list"],
  annotations: { readOnlyHint: true },
  handler: async () =>
    executeGetItemsApiCall<ReturnType<UFormKitApiClient["getFolders"]>, UFormKitApiClient>(
      (client) => client.getFolders(CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(listFormFoldersTool);
