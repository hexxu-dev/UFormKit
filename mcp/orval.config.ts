// Loads .env, so the transformer below can ask the connected Umbraco which
// version it is (it needs UMBRACO_BASE_URL / UMBRACO_CLIENT_ID /
// UMBRACO_CLIENT_SECRET, which live there rather than in the shell).
import "./src/load-env.js";

import { defineConfig, type HookFunction } from "orval";
import {
  orvalImportFixer,
  relaxUntypedArrays,
  postProcessZodFiles,
  createUmbracoTargetMajorTransformer,
} from "@umbraco-cms/mcp-server-sdk/orval";

/**
 * The UFormKit Management API spec, committed so generation is reproducible.
 * Refresh it from a site running the matching UFormKit package:
 *   <site>/umbraco/swagger/uformkit-management/swagger.json
 */
const SPEC = "./src/umbraco-api/api/uformkit-management.json";

/**
 * Stamps the Umbraco major this server targets into
 * src/config/umbraco-target.generated.ts, read from the instance in .env
 * (GET /umbraco/management/api/v1/server/information). Generation fails without
 * credentials rather than guessing — see CLAUDE.md, "Umbraco Target Major".
 */
const stampTargetMajor = createUmbracoTargetMajorTransformer({
  outputPath: "./src/config/umbraco-target.generated.ts",
});

export default defineConfig({
  uformkitApi: {
    input: {
      target: SPEC,
      unsafeDisableValidation: true,
      override: {
        transformer: (spec) => stampTargetMajor(relaxUntypedArrays(spec)),
      },
    },
    output: {
      target: "./src/umbraco-api/api/generated/uformkitApi.ts",
      client: "axios",
      mode: "single",
      clean: false,
      override: {
        mutator: {
          path: "./src/umbraco-api/api/client.ts",
          name: "customInstance",
        },
      },
    },
    hooks: {
      afterAllFilesWrite: orvalImportFixer as HookFunction,
    },
  },

  uformkitApiZod: {
    input: {
      target: SPEC,
      unsafeDisableValidation: true,
      override: {
        transformer: relaxUntypedArrays,
      },
    },
    output: {
      target: "./src/umbraco-api/api/generated/uformkitApi.zod.ts",
      client: "zod",
      mode: "single",
      clean: false,
      override: {
        zod: {
          dateTimeOptions: {
            local: true,
            offset: true,
          },
          coerce: {
            query: ["number", "boolean"],
          },
        },
      },
    },
    hooks: {
      afterAllFilesWrite: postProcessZodFiles as HookFunction,
    },
  },
});
