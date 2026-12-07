/**
 * Integration tests: every UFormKit tool against the real site in .env.
 * Creates its own folder and forms, and moves them to the recycle bin afterwards.
 */

import { jest } from "@jest/globals";
import { UmbracoManagementClient, CAPTURE_RAW_HTTP_RESPONSE } from "@umbraco-cms/mcp-server-sdk";
import {
  setupTestEnvironment,
  createMockRequestHandlerExtra,
  getStructuredContent,
  getResultText,
} from "@umbraco-cms/mcp-server-sdk/testing";
import { z } from "zod";
import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import formCollection from "../form/index.js";
import submissionCollection from "../submission/index.js";

const tools = Object.fromEntries(
  [...formCollection.tools({}), ...submissionCollection.tools({})].map((t) => [t.name, t])
);

async function call(name: string, args: Record<string, unknown> = {}): Promise<CallToolResult> {
  const tool = tools[name];
  if (!tool) throw new Error(`No tool ${name}`);
  return (await (tool.handler as any)(args, createMockRequestHandlerExtra())) as CallToolResult;
}

async function ok<T = any>(name: string, args: Record<string, unknown> = {}): Promise<T> {
  const result = await call(name, args);
  if (result.isError) throw new Error(`${name} failed: ${getResultText(result)}`);
  return getStructuredContent(result) as T;
}

const run = Date.now().toString(36);
let folderId: string;
let formId: string;

describe("UFormKit tools", () => {
  setupTestEnvironment();
  jest.setTimeout(60000);

  afterAll(async () => {
    if (folderId) {
      // There is no delete-form tool on purpose; clean up through the CMS Management API.
      await UmbracoManagementClient(
        { url: `/umbraco/management/api/v1/document/${folderId}/move-to-recycle-bin`, method: "PUT" },
        CAPTURE_RAW_HTTP_RESPONSE
      );
    }
  });

  it("every output schema is an object, as MCP clients require", () => {
    for (const tool of Object.values(tools)) {
      if (tool.outputSchema) {
        expect({ tool: tool.name, type: z.toJSONSchema(tool.outputSchema as z.ZodType).type }).toEqual({ tool: tool.name, type: "object" });
      }
    }
  });

  it("get-uformkit-info reports the API version", async () => {
    const info = await ok("get-uformkit-info");
    expect(info.apiVersion).toBe("1.0");
    expect(info.packageVersion).toMatch(/^\d+\.\d+\.\d+/);
  });

  it("create-form-folder and list-form-folders", async () => {
    const folder = await ok("create-form-folder", { name: `MCP test ${run}` });
    folderId = folder.id;
    const folders = await ok<any>("list-form-folders");
    const list = folders.items;
    expect(list.some((f: any) => f.id === folderId)).toBe(true);
  });

  it("validate-form-template flags problems in a draft", async () => {
    const result = await ok("validate-form-template", {
      template: "[text* your-name] [email your-name]",
      mail: { to: "a@example.test", subject: "[topic]", messageBody: "[your-name]" },
    });
    const codes = result.issues.map((i: any) => i.code);
    expect(result.isValid).toBe(false);
    expect(codes).toEqual(expect.arrayContaining(["tag.duplicateName", "template.noSubmit", "mail.unknownTag"]));
  });

  it("validate-form-template warns about SQL options and attachments outside the web root", async () => {
    const result = await ok("validate-form-template", {
      template: '[select topic "query:SELECT text FROM umbracoNode"] [submit "Send"]',
      mail: { to: "a@example.test", subject: "Hi", messageBody: "[topic]", fileAttachments: "../appsettings.json\nmedia/brochure.pdf" },
    });
    const codes = result.issues.map((i: any) => i.code);
    expect(codes).toEqual(expect.arrayContaining(["tag.databaseQuery", "attachments.outsideWebRoot"]));
    const outside = result.issues.filter((i: any) => i.code === "attachments.outsideWebRoot");
    expect(outside).toHaveLength(1);
    expect(outside[0].message).toContain("../appsettings.json");
  });

  it("validate-form-template flags rooted attachment paths, unreadable tags and unknown tag types", async () => {
    const result = await ok("validate-form-template", {
      template: '[text* ім\'я] [selectx topic "A"] [text* your-name] [submit "Send"]',
      mail: { to: "a@example.test", subject: "Hi", messageBody: "[your-name]", fileAttachments: "/etc/passwd\nmedia/brochure.pdf" },
    });
    const byCode = (code: string) => result.issues.filter((i: any) => i.code === code);
    expect(byCode("attachments.outsideWebRoot").map((i: any) => i.message)).toEqual([expect.stringContaining("/etc/passwd")]);
    expect(byCode("tag.unreadable")).toHaveLength(1);
    expect(byCode("tag.missingName")).toHaveLength(0);
    expect(byCode("tag.unknownType").map((i: any) => i.message)).toEqual([expect.stringContaining("[selectx topic")]);
  });

  it("date inputs require an offset", () => {
    // Handlers are called directly here, so check the input schema the MCP client is validated against.
    const purge = z.object(tools["purge-form-submissions"].inputSchema as z.ZodRawShape);
    const base = { formId: "00000000-0000-0000-0000-000000000001", dryRun: true };
    expect(purge.safeParse({ ...base, olderThan: "2026-01-01T00:00:00" }).success).toBe(false);
    expect(purge.safeParse({ ...base, olderThan: "2026-01-01T00:00:00Z" }).success).toBe(true);
    expect(purge.safeParse({ ...base, olderThan: "2026-01-01T00:00:00+02:00" }).success).toBe(true);

    const list = z.object(tools["list-form-submissions"].inputSchema as z.ZodRawShape);
    expect(list.safeParse({ formId: base.formId, from: "2026-01-01T00:00" }).success).toBe(false);
  });

  it("create-form uses the starter template and defaults, and publishes", async () => {
    const form = await ok("create-form", {
      name: `MCP contact ${run}`,
      folderId,
      mail: { to: "test@example.test", from: "noreply@example.test" },
      publish: true,
    });
    formId = form.id;
    expect(form.isPublished).toBe(true);
    expect(form.tags.map((t: any) => t.name)).toEqual(["your-name", "your-email", "your-subject", "your-message", ""]);
    expect(form.mail.subject).toBe("[your-subject]");
    expect(form.messages.sendersMessageSuccess).toMatch(/^Thank you/);
    expect(form.renderSnippet).toContain(formId);
  });

  it("create-form with publish names the created form when publishing fails", async () => {
    const result = await call("create-form", {
      name: `MCP unpublishable ${run}`,
      folderId,
      template: '[text* your-name] [submit "Send"]',
      mail: { to: "test@example.test", subject: "Hi", messageBody: "[your-name]", from: "" },
      publish: true,
    });
    expect(result.isError).toBe(true);
    const text = getResultText(result);
    expect(text).toContain("PublishFailed");
    expect(text).toMatch(/created with id [0-9a-f-]{36}/);
  });

  it("get-form, list-forms and validate-form", async () => {
    const form = await ok("get-form", { id: formId });
    expect(form.name).toBe(`MCP contact ${run}`);

    const list = await ok("list-forms", { take: 10, folderId, filter: `MCP contact ${run}` });
    expect(list.total).toBe(1);
    expect(list.items[0].id).toBe(formId);

    // % and _ are literal text in the filter, not SQL wildcards.
    const wildcard = await ok("list-forms", { take: 10, folderId, filter: "_" });
    expect(wildcard.total).toBe(0);

    const blank = await call("update-form", { id: formId, name: "   " });
    expect(blank.isError).toBe(true);
    expect(getResultText(blank)).toContain("InvalidName");

    const validation = await ok("validate-form", { id: formId });
    expect(validation.isValid).toBe(true);
  });

  it("update-form changes only what is sent, then publish-form publishes it", async () => {
    const updated = await ok("update-form", {
      id: formId,
      settings: { useHoneypot: true },
      messages: { uploadedFileIsTooLarge: "Too big" },
    });
    expect(updated.settings.useHoneypot).toBe(true);
    expect(updated.messages.uploadedFileIsTooLarge).toBe("Too big");
    expect(updated.mail.to).toBe("test@example.test");
    expect(updated.hasUnpublishedChanges).toBe(true);

    const published = await ok("publish-form", { id: formId });
    expect(published.hasUnpublishedChanges).toBe(false);
  });

  it("returns an error result for an unknown form", async () => {
    const result = await call("get-form", { id: "00000000-0000-0000-0000-000000000001" });
    expect(result.isError).toBe(true);
    expect(getResultText(result)).toContain("FormNotFound");
  });

  it("submission tools work on a form without submissions", async () => {
    const list = await ok("list-form-submissions", { formId, take: 10 });
    expect(list.total).toBe(0);

    // Dates with an offset are accepted and compared in UTC.
    const ranged = await ok("list-form-submissions", { formId, take: 10, from: "2020-01-01T00:00:00+02:00", to: "2099-01-01T00:00:00Z" });
    expect(ranged.total).toBe(0);

    const csv = await call("export-form-submissions", { formId });
    expect(csv.isError).toBeFalsy();
    expect(getResultText(csv)).toMatch(/^id,formId,createDate,sentAt,message/);

    const json = await call("export-form-submissions", { formId, format: "json" });
    expect(JSON.parse(getResultText(json))).toEqual([]);

    const future = new Date(Date.now() + 86400000).toISOString();
    const dry = await ok("purge-form-submissions", { formId, olderThan: future, dryRun: true });
    expect(dry).toMatchObject({ count: 0, dryRun: true });

    const missing = await call("delete-form-submission", { id: "00000000-0000-0000-0000-000000000001" });
    expect(missing.isError).toBe(true);
  });
});
