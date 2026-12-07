import { ToolCollectionExport } from "@umbraco-cms/mcp-server-sdk";
import listFormSubmissionsTool from "./get/list-form-submissions.js";
import getFormSubmissionTool from "./get/get-form-submission.js";
import exportFormSubmissionsTool from "./get/export-form-submissions.js";
import deleteFormSubmissionTool from "./delete/delete-form-submission.js";
import purgeFormSubmissionsTool from "./post/purge-form-submissions.js";

const collection: ToolCollectionExport = {
  metadata: {
    name: "submission",
    displayName: "UFormKit Submissions",
    description: "Stored UFormKit form submissions: listing, export, deletion and retention purges",
    dependencies: ["form"],
  },
  tools: () => [
    listFormSubmissionsTool,
    getFormSubmissionTool,
    exportFormSubmissionsTool,
    deleteFormSubmissionTool,
    purgeFormSubmissionsTool,
  ],
};

export default collection;
