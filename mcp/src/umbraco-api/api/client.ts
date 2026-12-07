/**
 * API Client Configuration
 *
 * The HTTP mutator used by the Orval-generated client. Every call goes through
 * the SDK's UmbracoManagementClient, which authenticates with the API user's
 * client credentials (stdio) and resolves URLs against UMBRACO_BASE_URL.
 */

import { UmbracoManagementClient, type HttpResponse } from "@umbraco-cms/mcp-server-sdk";

interface RequestConfig {
  method?: string;
  url?: string;
  data?: unknown;
  params?: Record<string, unknown>;
  headers?: Record<string, string>;
  [key: string]: unknown;
}

/**
 * Orval mutator. Pass CAPTURE_RAW_HTTP_RESPONSE as `options` to get the full
 * HttpResponse (status, headers, data) instead of just the data, as the SDK's
 * API-call helpers expect.
 */
export const customInstance = async <T>(
  config: RequestConfig,
  options?: RequestConfig
): Promise<HttpResponse<T> | T> => {
  const mergedConfig = { ...config, ...options };
  return UmbracoManagementClient<T>(mergedConfig as any, mergedConfig as any);
};

export default customInstance;

export const CAPTURE_RAW_HTTP_RESPONSE = { returnFullResponse: true };
