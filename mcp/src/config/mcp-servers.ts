/**
 * MCP Server Chain Configuration
 *
 * The Umbraco CMS Developer MCP runs as a child process; its tools are proxied
 * to the client with a "cms--" prefix (cms--get-document, ...), so one connection
 * covers both UFormKit and the rest of the CMS. Disable with DISABLE_MCP_CHAINING=true.
 */

import { fileURLToPath } from "node:url";
import type { McpServerConfig } from "@umbraco-cms/mcp-server-sdk";

// The CMS Developer MCP is an exact-pinned dependency (package.json), started from node_modules
// rather than `npx -y`: nothing is downloaded at startup, and the version that receives the
// client secret is the one in the lockfile. Its "." export is its CLI entry (bin "umbraco").
const cmsDeveloperMcpEntry = fileURLToPath(import.meta.resolve("@umbraco-cms/mcp-dev"));

export const mcpServers: McpServerConfig[] = [
  {
    name: "cms",
    command: process.execPath,
    args: [cmsDeveloperMcpEntry],
    env: {
      UMBRACO_BASE_URL: process.env.UMBRACO_BASE_URL || "",
      UMBRACO_CLIENT_ID: process.env.UMBRACO_CLIENT_ID || "",
      UMBRACO_CLIENT_SECRET: process.env.UMBRACO_CLIENT_SECRET || "",
    },
    proxyTools: true,
  },
];
