/**
 * Server Configuration
 *
 * Extends the base Umbraco MCP config (UMBRACO_BASE_URL, UMBRACO_CLIENT_ID,
 * UMBRACO_CLIENT_SECRET, UMBRACO_TOOL_MODES, UMBRACO_INCLUDE_SLICES,
 * UMBRACO_EXCLUDE_SLICES, UMBRACO_READONLY, ...) with this server's own fields.
 */

import {
  getServerConfig,
  resetServerConfig,
  type ConfigFieldDefinition,
  type UmbracoServerConfig,
  type GetServerConfigResult,
} from "@umbraco-cms/mcp-server-sdk";

export interface UFormKitServerCustomConfig {
  /** Don't start the chained CMS Developer MCP; expose only the UFormKit tools. */
  disableMcpChaining?: boolean;
  /**
   * Overrides the Umbraco major this server targets for the startup version check.
   * Leave unset to use UMBRACO_TARGET_MAJOR from config/umbraco-target.generated.ts.
   */
  expectedUmbracoMajor?: string;
}

const customFields: ConfigFieldDefinition[] = [
  {
    name: "disableMcpChaining",
    envVar: "DISABLE_MCP_CHAINING",
    cliFlag: "disable-mcp-chaining",
    type: "boolean",
  },
  {
    name: "expectedUmbracoMajor",
    envVar: "UMBRACO_EXPECTED_MAJOR",
    cliFlag: "umbraco-expected-major",
    type: "string",
  },
];

export interface ServerConfig {
  umbraco: UmbracoServerConfig;
  custom: UFormKitServerCustomConfig;
  cliFlags: GetServerConfigResult["cliFlags"];
}

let cachedConfig: ServerConfig | null = null;

/**
 * Load server configuration from CLI arguments and environment variables.
 * @param isStdioMode - Whether the server runs over stdio (suppresses logging to stdout).
 */
export async function loadServerConfig(isStdioMode: boolean): Promise<ServerConfig> {
  if (cachedConfig) {
    return cachedConfig;
  }

  const { config, custom, cliFlags } = await getServerConfig(isStdioMode, {
    additionalFields: customFields,
  });

  cachedConfig = {
    umbraco: config,
    custom: custom as UFormKitServerCustomConfig,
    cliFlags,
  };

  return cachedConfig;
}

export function clearConfigCache(): void {
  cachedConfig = null;
  resetServerConfig();
}

export function getCustomFieldDefinitions(): ConfigFieldDefinition[] {
  return [...customFields];
}
