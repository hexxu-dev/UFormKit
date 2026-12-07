import { ToolCollectionExport } from "@umbraco-cms/mcp-server-sdk";
import getUFormKitInfoTool from "./get/get-uformkit-info.js";
import listFormFoldersTool from "./get/list-form-folders.js";
import listFormsTool from "./get/list-forms.js";
import getFormTool from "./get/get-form.js";
import validateFormTool from "./get/validate-form.js";
import validateFormTemplateTool from "./post/validate-form-template.js";
import createFormFolderTool from "./post/create-form-folder.js";
import createFormTool from "./post/create-form.js";
import publishFormTool from "./post/publish-form.js";
import updateFormTool from "./put/update-form.js";

const collection: ToolCollectionExport = {
  metadata: {
    name: "form",
    displayName: "UFormKit Forms",
    description: "UFormKit contact forms: templates, mail settings, messages, validation and publishing",
  },
  tools: () => [
    getUFormKitInfoTool,
    listFormFoldersTool,
    listFormsTool,
    getFormTool,
    validateFormTool,
    validateFormTemplateTool,
    createFormFolderTool,
    createFormTool,
    updateFormTool,
    publishFormTool,
  ],
};

export default collection;
