using System.ComponentModel.DataAnnotations;

namespace UFormKit.ManagementApi.Models;

/// <summary>A form in a list: enough to pick one, without its template or settings.</summary>
public class FormSummaryResponseModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? FolderId { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreateDate { get; set; }
    public DateTime UpdateDate { get; set; }
    public int SubmissionCount { get; set; }
}

/// <summary>A form with everything that can be edited on it.</summary>
public class FormResponseModel : FormSummaryResponseModel
{
    /// <summary>Whether the saved version differs from the published one.</summary>
    public bool HasUnpublishedChanges { get; set; }

    /// <summary>The form template: HTML with form tags such as <c>[text* your-name]</c>.</summary>
    public string Template { get; set; } = string.Empty;

    public FormMailModel Mail { get; set; } = new();
    public FormMessagesModel Messages { get; set; } = new();
    public FormSettingsModel Settings { get; set; } = new();

    /// <summary>The form tags parsed from <see cref="Template" />.</summary>
    public List<FormTagResponseModel> Tags { get; set; } = new();

    /// <summary>Razor to render this form on a template.</summary>
    public string RenderSnippet { get; set; } = string.Empty;
}

/// <summary>
///     Mail settings. Mail tags such as <c>[your-email]</c> are replaced with submitted values.
///     On requests, a null property is left unchanged; an empty string clears it.
/// </summary>
public class FormMailModel
{
    /// <summary>Recipient(s), comma separated. Property alias <c>to</c>.</summary>
    public string? To { get; set; }

    /// <summary>Sender. Empty falls back to the SMTP From setting. Property alias <c>from</c>.</summary>
    public string? From { get; set; }

    public string? Subject { get; set; }
    public string? Cc { get; set; }
    public string? Bcc { get; set; }
    public string? ReplyTo { get; set; }

    /// <summary>Email body. Property alias <c>messageBody</c>.</summary>
    public string? MessageBody { get; set; }

    /// <summary>Send the body as HTML. Property alias <c>useHTMLContentType</c>.</summary>
    public bool? UseHtmlContentType { get; set; }

    /// <summary>Drop body lines whose mail tags are empty. Property alias <c>excludeLinesWithBlankMailTagsFromOutput</c>.</summary>
    public bool? ExcludeLinesWithBlankMailTags { get; set; }

    /// <summary>Strip URLs from the body. Property alias <c>excludeLinks</c>.</summary>
    public bool? ExcludeLinks { get; set; }

    /// <summary>
    ///     One per line: <c>[file-field]</c> for an uploaded file, or a path under wwwroot for a fixed file.
    ///     Property alias <c>fileAttachments</c>.
    /// </summary>
    public string? FileAttachments { get; set; }
}

/// <summary>
///     Messages shown to the visitor. Property aliases are the Umbraco ones, noted per property.
///     On requests, a null property is left unchanged; an empty string clears it.
/// </summary>
public class FormMessagesModel
{
    /// <summary><c>sendersMessageSuccess</c></summary>
    public string? SendersMessageSuccess { get; set; }

    /// <summary><c>sendersMessageFailedToSend</c></summary>
    public string? SendersMessageFailedToSend { get; set; }

    /// <summary><c>validationErrorsOccurred</c></summary>
    public string? ValidationErrorsOccurred { get; set; }

    /// <summary><c>thereAreTermsThatTheSenderMustAccept</c></summary>
    public string? ThereAreTermsThatTheSenderMustAccept { get; set; }

    /// <summary><c>thereIsAFieldThatTheSenderMustFillIn</c></summary>
    public string? ThereIsAFieldThatTheSenderMustFillIn { get; set; }

    /// <summary><c>thereIsAFieldWithInputThatIsLongerThanTheMaximumAllowedLength</c></summary>
    public string? ThereIsAFieldWithInputThatIsLongerThanTheMaximumAllowedLength { get; set; }

    /// <summary><c>thereIsAFieldWithInputThatIsShorterThanTheMinimumAllowedLength</c></summary>
    public string? ThereIsAFieldWithInputThatIsShorterThanTheMinimumAllowedLength { get; set; }

    /// <summary><c>uploadingAFileFailsForAnyReason</c></summary>
    public string? UploadingAFileFailsForAnyReason { get; set; }

    /// <summary><c>uploadedFileIsNotAllowedForFileType</c></summary>
    public string? UploadedFileIsNotAllowedForFileType { get; set; }

    /// <summary><c>uploadedFileIsTooLarge</c></summary>
    public string? UploadedFileIsTooLarge { get; set; }

    /// <summary><c>dateFormatThatTheSenderEnteredIsInvalid</c></summary>
    public string? DateFormatThatTheSenderEnteredIsInvalid { get; set; }

    /// <summary><c>dateIsEarlierThanMinimumLimit</c></summary>
    public string? DateIsEarlierThanMinimumLimit { get; set; }

    /// <summary><c>dateIsLaterThanMaximumLimit</c></summary>
    public string? DateIsLaterThanMaximumLimit { get; set; }

    /// <summary><c>numberFormatThatTheSenderEnteredIsInvalid</c></summary>
    public string? NumberFormatThatTheSenderEnteredIsInvalid { get; set; }

    /// <summary><c>numberIsSmallerThanMinimumLimit</c></summary>
    public string? NumberIsSmallerThanMinimumLimit { get; set; }

    /// <summary><c>numberIsLargerThanMaximumLimit</c></summary>
    public string? NumberIsLargerThanMaximumLimit { get; set; }

    /// <summary><c>emailAddressThatTheSenderEnteredIsInvalid</c></summary>
    public string? EmailAddressThatTheSenderEnteredIsInvalid { get; set; }

    /// <summary><c>uRLThatTheSenderEnteredIsInvalid</c></summary>
    public string? UrlThatTheSenderEnteredIsInvalid { get; set; }

    /// <summary><c>telephoneNumberThatTheSenderEnteredIsInvalid</c></summary>
    public string? TelephoneNumberThatTheSenderEnteredIsInvalid { get; set; }
}

/// <summary>
///     Spam protection and behaviour. On requests, a null property is left unchanged.
/// </summary>
public class FormSettingsModel
{
    /// <summary><c>useRecaptcha</c>. Needs UFormKit:Recaptcha keys in appsettings.</summary>
    public bool? UseRecaptcha { get; set; }

    /// <summary><c>useHoneypot</c></summary>
    public bool? UseHoneypot { get; set; }

    /// <summary><c>useCloudflareTurnstile</c>. Needs UFormKit:CloudflareTurnstile keys in appsettings.</summary>
    public bool? UseCloudflareTurnstile { get; set; }

    /// <summary><c>doNotStoreData</c>: when true, submissions are emailed but not saved.</summary>
    public bool? DoNotStoreData { get; set; }

    /// <summary><c>demoMode</c>: when true, nothing is sent or stored.</summary>
    public bool? DemoMode { get; set; }

    /// <summary><c>redirectToPage</c>: document to redirect to after a successful submit. Use <see cref="ClearRedirectToPage" /> to remove it.</summary>
    public Guid? RedirectToPageId { get; set; }

    /// <summary>Requests only: set true to remove the redirect page.</summary>
    public bool? ClearRedirectToPage { get; set; }

    /// <summary><c>blockIPAddresses</c>: comma separated, <c>*</c> wildcards allowed.</summary>
    public string? BlockIpAddresses { get; set; }
}

public class FormTagResponseModel
{
    /// <summary>Tag type as written, e.g. <c>text*</c>.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Tag type without the required marker, e.g. <c>text</c>.</summary>
    public string BaseType { get; set; } = string.Empty;

    /// <summary>Field name; the mail tag for it is <c>[Name]</c>.</summary>
    public string Name { get; set; } = string.Empty;

    public bool IsRequired { get; set; }
    public List<string> Options { get; set; } = new();
    public List<string> Values { get; set; } = new();

    /// <summary>Content between an opening and closing tag, e.g. the text of an acceptance tag.</summary>
    public string? Content { get; set; }
}

public class CreateFormRequestModel
{
    [Required]
    [StringLength(255, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>The UForm Kit folder to create the form in. Optional when the site has exactly one folder.</summary>
    public Guid? FolderId { get; set; }

    /// <summary>The form template. Defaults to the starter template (name, email, subject, message).</summary>
    public string? Template { get; set; }

    public FormMailModel? Mail { get; set; }
    public FormMessagesModel? Messages { get; set; }
    public FormSettingsModel? Settings { get; set; }

    /// <summary>Publish straight away, so the form can be rendered on the site.</summary>
    public bool Publish { get; set; }
}

public class UpdateFormRequestModel
{
    [StringLength(255, MinimumLength = 1)]
    public string? Name { get; set; }

    public string? Template { get; set; }
    public FormMailModel? Mail { get; set; }
    public FormMessagesModel? Messages { get; set; }
    public FormSettingsModel? Settings { get; set; }

    /// <summary>Publish after saving.</summary>
    public bool Publish { get; set; }
}

public class ValidateTemplateRequestModel
{
    public string? Template { get; set; }
    public FormMailModel? Mail { get; set; }
}

public class TemplateValidationResponseModel
{
    public bool IsValid { get; set; }
    public List<TemplateValidationIssueModel> Issues { get; set; } = new();
    public List<FormTagResponseModel> Tags { get; set; } = new();
}

public class TemplateValidationIssueModel
{
    /// <summary>error, warning or info.</summary>
    public string Severity { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Field { get; set; }
}

public class PublishFormResponseModel
{
    public Guid Id { get; set; }
    public bool IsPublished { get; set; }
}

public class FormFolderResponseModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int FormCount { get; set; }
}

public class CreateFolderRequestModel
{
    [Required]
    [StringLength(255, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;
}

public class UFormKitInfoResponseModel
{
    /// <summary>Installed UFormKit package version.</summary>
    public string PackageVersion { get; set; } = string.Empty;

    /// <summary>Version of this Management API; bumped on breaking changes.</summary>
    public string ApiVersion { get; set; } = string.Empty;
}
