# CLAUDE.md

Guidance for working on the UFormKit MCP server (`@hexxu/uformkit-mcp`).

## What this is

A stdio MCP server built on `@umbraco-cms/mcp-server-sdk` (scaffolded with `@umbraco-cms/create-umbraco-mcp-server` 1.1.3). It wraps the **UFormKit Management API** that ships in the `UFormKit` NuGet package (`../src/UFormKit.V17/ManagementApi/`, routes `/umbraco/management/api/v1/uformkit/...`, OpenAPI document `uformkit-management`) and chains the Umbraco CMS Developer MCP (`@umbraco-cms/mcp-dev`, an exact-pinned dependency started from node_modules; bump it deliberately), whose tools are proxied as `cms--*`.

The npm major tracks the Umbraco major (17.x = Umbraco 17, dist-tag `lts-17`), like `@umbraco-forms/mcp`.

## Commands

```bash
npm run compile        # Type-check only
npm run build          # tsup + tool-types codegen (dist/tool-types.d.ts)
npm run generate       # Orval client + Zod schemas from the committed spec; needs .env credentials
npm test               # Integration tests against the site in .env
node dist/index.js --list-tools
node dist/index.js --call <tool> --call-args '{"id":"..."}'
```

Always use the npm scripts for compile/build/test.

## Layout

```
src/
├── index.ts                       # Entry point: client, collections, version check, chaining, instructions
├── collections.ts                 # ./collections export for in-process chaining (also exports createApiClient)
├── config/                        # mode-registry, slice-registry, mcp-servers (chain), server-config
├── umbraco-api/
│   ├── api/
│   │   ├── uformkit-management.json   # Committed OpenAPI spec of the UFormKit Management API
│   │   ├── client.ts                  # Orval mutator -> SDK UmbracoManagementClient
│   │   └── generated/                 # Orval output; never edit by hand
│   └── tools/
│       ├── api-client.ts              # UFormKitApiClient type
│       ├── form/                      # get/ post/ put/ + index.ts (collection "form")
│       └── submission/                # get/ post/ delete/ + index.ts (collection "submission")
```

## Changing the API

1. Change the C# Management API, run the TestSite, and save
   `https://localhost:44363/umbraco/swagger/uformkit-management/swagger.json` over `src/umbraco-api/api/uformkit-management.json`.
2. `npm run generate`, then update or add tools.
3. Operation ids come from the C# action names (`UFormKitOperationIdHandler`), so renaming an action renames the generated client method.

## Tool conventions

- One file per tool in an operation folder; `export default withStandardDecorators(tool)`.
- Input/output schemas from `generated/uformkitApi.zod.ts`; override a field with `.describe()` to give the model guidance.
- Every tool sets `slices` and `annotations`. `readOnlyHint: true` is what `UMBRACO_READONLY` keeps; deletes set `destructiveHint: true`.
- Tool names are kebab-case and say "form" so they stay unambiguous next to the proxied `cms--` tools.
- Always pass `CAPTURE_RAW_HTTP_RESPONSE` to client methods used with the SDK helpers.
- MCP output schemas must be objects. For an endpoint that returns an array, use
  `executeGetItemsApiCall` and `z.object({ items: <arraySchema> })` (see `list-form-folders`);
  a test guards this, since calling handlers directly doesn't hit the client-side check.

## Umbraco target major

`npm run generate` stamps `src/config/umbraco-target.generated.ts` from the connected instance
(`GET /umbraco/management/api/v1/server/information`), so it needs `UMBRACO_BASE_URL`,
`UMBRACO_CLIENT_ID` and `UMBRACO_CLIENT_SECRET` in `.env`, and fails rather than guess.
Never edit that file by hand. At startup `runStartupVersionCheck` compares it with the site and
blocks the first tool call on a mismatch.

## Testing

Integration tests run against a real Umbraco site with UFormKit (the repo's TestSite at
https://localhost:44363) and an API user whose client credentials are in `.env`. Create the API
user in the backoffice (Users → Create → API user, Administrators or a group with Content access,
then add client credentials). Tests create their own folder/forms and clean up after themselves.
