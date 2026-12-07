import {
  withStandardDecorators,
  executeGetApiCall,
  CAPTURE_RAW_HTTP_RESPONSE,
  ToolDefinition,
} from "@umbraco-cms/mcp-server-sdk";
import type { UFormKitApiClient } from "../../api-client.js";
import { getInfoResponse } from "../../../api/generated/uformkitApi.zod.js";

const outputSchema = getInfoResponse;

const getUFormKitInfoTool: ToolDefinition<undefined, typeof outputSchema> = {
  name: "get-uformkit-info",
  description:
    "Gets the UFormKit package version installed on the site and the version of its Management API. " +
    "If it succeeds, the site has the UFormKit Management API and the other tools work; compatibility is apiVersion, packageVersion is for information. " +
    "If it fails with 404, the installed UFormKit is too old to have the Management API.",
  outputSchema,
  slices: ["read"],
  annotations: { readOnlyHint: true },
  handler: async () =>
    executeGetApiCall<ReturnType<UFormKitApiClient["getInfo"]>, UFormKitApiClient>(
      (client) => client.getInfo(CAPTURE_RAW_HTTP_RESPONSE)
    ),
};

export default withStandardDecorators(getUFormKitInfoTool);
