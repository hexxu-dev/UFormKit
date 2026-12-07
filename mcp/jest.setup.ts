import "./src/load-env.js";
import https from "node:https";
import { configureApiClient, initializeUmbracoFetch, isLoopbackUrl } from "@umbraco-cms/mcp-server-sdk";
import { getUFormKitManagementAPI } from "./src/umbraco-api/api/generated/uformkitApi.js";

const baseUrl = process.env.UMBRACO_BASE_URL || "http://localhost:9999";

// Accept the local instance's self-signed certificate. Local only: the SDK
// refuses to start with NODE_TLS_REJECT_UNAUTHORIZED=0 and a remote base URL.
const isLocal = isLoopbackUrl(baseUrl);
if (isLocal) {
  process.env.NODE_TLS_REJECT_UNAUTHORIZED = "0";
  // process.env alone isn't sufficient in Jest's VM module context
  https.globalAgent.options.rejectUnauthorized = false;
}

// Use undici's fetch so the agent above (self-signed certificate on localhost) applies.
if (process.env.UMBRACO_BASE_URL) {
  const { Agent, setGlobalDispatcher, fetch: undiciFetch } = await import("undici");
  const agent = new Agent({ connect: { rejectUnauthorized: !isLocal } });
  setGlobalDispatcher(agent);
  globalThis.fetch = undiciFetch as typeof globalThis.fetch;
}

// Integration tests talk to the real site in .env with the API user's credentials.
initializeUmbracoFetch({
  baseUrl,
  clientId: process.env.UMBRACO_CLIENT_ID || "test-client",
  clientSecret: process.env.UMBRACO_CLIENT_SECRET || "test-secret",
});

// The tools resolve their client through the SDK, as index.ts sets up for the server.
configureApiClient(() => getUFormKitManagementAPI());
