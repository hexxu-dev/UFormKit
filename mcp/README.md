# UFormKit MCP Server

An [MCP](https://modelcontextprotocol.io) server for [UFormKit](https://marketplace.umbraco.com/package/uformkit), the contact form package for Umbraco. It lets AI tools such as Claude Code, Claude Desktop, Cursor or VS Code create and edit forms, check templates, and work with stored submissions.

It also starts the official [Umbraco CMS Developer MCP](https://www.npmjs.com/package/@umbraco-cms/mcp-dev) and passes its tools through with a `cms--` prefix, so one connection covers UFormKit and the rest of the CMS.

## Requirements

| | |
|---|---|
| Umbraco | 17 |
| UFormKit | 2.1 or later (adds the Management API this server calls) |
| Node.js | 22.23.4+, 24.22.1+ or 26.12.1+ |

## Setup

### 1. Create an API user in Umbraco

1. In the backoffice, go to **Users**, choose **Create** → **API user**.
2. Add it to a user group with access to the **Content** section (forms and submissions are content). For the chained CMS tools, give it the sections those should reach.
3. On the user, add **Client credentials**: a client ID starting with `umbraco-back-office-` (for example `umbraco-back-office-uformkit-mcp`) and a secret.

The API user's permissions are the real boundary on what an AI agent can do: the UFormKit API checks the user's content start nodes and their permissions (Browse, Create, Update, Publish, Delete) on every folder, form and submission it touches, and lists only what the user can browse. Tool filtering (below) is a convenience on top.

Two existing UFormKit features reach beyond the form itself: select options loaded with `"query:<SQL>"`, which run SQL on the site database, and file attachment paths outside the web root. Through the API, only administrators can add either. Keep the API user out of the Administrators group unless it needs them.

### 2. Add the server to your AI tool

Most clients take this shape (Claude Desktop: `claude_desktop_config.json`; Cursor: `.cursor/mcp.json`; VS Code: `.vscode/mcp.json` under `servers`):

```json
{
  "mcpServers": {
    "uformkit": {
      "command": "npx",
      "args": ["-y", "@hexxu/uformkit-mcp@17"],
      "env": {
        "UMBRACO_BASE_URL": "https://your-site.example",
        "UMBRACO_CLIENT_ID": "umbraco-back-office-uformkit-mcp",
        "UMBRACO_CLIENT_SECRET": "your-secret"
      }
    }
  }
}
```

Claude Code:

```bash
claude mcp add uformkit \
  -e UMBRACO_BASE_URL=https://your-site.example \
  -e UMBRACO_CLIENT_ID=umbraco-back-office-uformkit-mcp \
  -e UMBRACO_CLIENT_SECRET=your-secret \
  -- npx -y @hexxu/uformkit-mcp@17
```

For a local site with a self-signed certificate, also set `NODE_TLS_REJECT_UNAUTHORIZED=0`. The server only accepts this for `localhost` addresses.

## Tools

### Forms

| Tool | What it does |
|---|---|
| `get-uformkit-info` | Installed UFormKit and API version |
| `list-form-folders` | UForm Kit folders that forms live in |
| `create-form-folder` | Creates a folder at the content root |
| `list-forms` | Forms with publish state and submission count; filter by name or folder |
| `get-form` | Template, parsed fields, mail settings, messages, settings and the Razor render snippet |
| `create-form` | Creates a form; the starter template and backoffice default messages fill anything left out |
| `update-form` | Changes only the values sent |
| `publish-form` | Publishes saved changes |
| `validate-form` | Checks a saved form: field names, submit button, required mail settings, mail tags that match no field |
| `validate-form-template` | The same checks on a draft, without saving |

### Submissions

| Tool | What it does |
|---|---|
| `list-form-submissions` | A form's stored submissions, newest first, optionally within a date range |
| `get-form-submission` | One submission |
| `export-form-submissions` | All of a form's submissions as CSV or JSON |
| `delete-form-submission` | Moves one submission to the recycle bin |
| `purge-form-submissions` | Moves every submission older than a date to the recycle bin; `dryRun` counts first |

Deleted submissions go to the Umbraco recycle bin and can be restored until it is emptied.

### Umbraco CMS tools

Everything from `@umbraco-cms/mcp-dev` (documents, media, document types, templates, ...) is available as `cms--<tool>`, for example to create the page a form is rendered on. Set `DISABLE_MCP_CHAINING=true` to leave them out.

## Configuration

| Variable | Purpose |
|---|---|
| `UMBRACO_BASE_URL` | The Umbraco site |
| `UMBRACO_CLIENT_ID` / `UMBRACO_CLIENT_SECRET` | The API user's client credentials |
| `UMBRACO_READONLY=true` | Only read tools; also applied to the chained CMS tools |
| `UMBRACO_TOOL_MODES` | `uformkit` (all), `uformkit-forms`, `uformkit-submissions`. Setting it also leaves out the chained `cms--` tools. An unknown name stops the server with an error |
| `UMBRACO_INCLUDE_SLICES` / `UMBRACO_EXCLUDE_SLICES` | `create`, `read`, `update`, `delete`, `list`, `publish` |
| `DISABLE_MCP_CHAINING=true` | Don't start the CMS Developer MCP |

Each variable also works as a command-line flag, for example `--umbraco-readonly`.

## Versions

The major version follows Umbraco: `17.x` is for Umbraco 17 and is published under the `lts-17` tag. Pin it with `@hexxu/uformkit-mcp@17`. At startup the server checks the site's Umbraco major and warns before the first tool call if it doesn't match.

## Development

```bash
cp .env.example .env     # point it at a local site with UFormKit and an API user
npm install
npm run generate         # regenerate the client from src/umbraco-api/api/uformkit-management.json
npm run build
npm test                 # integration tests against the site in .env
node dist/index.js --list-tools
```

To refresh the API spec after changing the UFormKit Management API, download `<site>/umbraco/swagger/uformkit-management/swagger.json` over `src/umbraco-api/api/uformkit-management.json` and run `npm run generate`.

## License

MIT
