namespace UFormKit.ManagementApi;

/// <summary>Document type and property aliases created by the package migration (Migrations/package.xml).</summary>
public static class UFormKitAliases
{
    public const string FolderType = "uFormKitHexxu";
    public const string FormType = "uFormHexxu";
    public const string SubmissionType = "uFormSubmission";

    public static class Form
    {
        public const string Template = "form";
        public const string UseRecaptcha = "useRecaptcha";
        public const string UseHoneypot = "useHoneypot";
        public const string UseCloudflareTurnstile = "useCloudflareTurnstile";
        public const string To = "to";
        public const string From = "from";
        public const string Subject = "subject";
        public const string Cc = "cc";
        public const string Bcc = "bcc";
        public const string ReplyTo = "replyTo";
        public const string MessageBody = "messageBody";
        public const string ExcludeLinesWithBlankMailTags = "excludeLinesWithBlankMailTagsFromOutput";
        public const string ExcludeLinks = "excludeLinks";
        public const string UseHtmlContentType = "useHTMLContentType";
        public const string FileAttachments = "fileAttachments";
        public const string SendersMessageSuccess = "sendersMessageSuccess";
        public const string SendersMessageFailedToSend = "sendersMessageFailedToSend";
        public const string ValidationErrorsOccurred = "validationErrorsOccurred";
        public const string ThereAreTermsThatTheSenderMustAccept = "thereAreTermsThatTheSenderMustAccept";
        public const string ThereIsAFieldThatTheSenderMustFillIn = "thereIsAFieldThatTheSenderMustFillIn";
        public const string ThereIsAFieldWithInputThatIsLongerThanTheMaximumAllowedLength = "thereIsAFieldWithInputThatIsLongerThanTheMaximumAllowedLength";
        public const string ThereIsAFieldWithInputThatIsShorterThanTheMinimumAllowedLength = "thereIsAFieldWithInputThatIsShorterThanTheMinimumAllowedLength";
        public const string UploadingAFileFailsForAnyReason = "uploadingAFileFailsForAnyReason";
        public const string UploadedFileIsNotAllowedForFileType = "uploadedFileIsNotAllowedForFileType";
        public const string UploadedFileIsTooLarge = "uploadedFileIsTooLarge";
        public const string DateFormatThatTheSenderEnteredIsInvalid = "dateFormatThatTheSenderEnteredIsInvalid";
        public const string DateIsEarlierThanMinimumLimit = "dateIsEarlierThanMinimumLimit";
        public const string DateIsLaterThanMaximumLimit = "dateIsLaterThanMaximumLimit";
        public const string NumberFormatThatTheSenderEnteredIsInvalid = "numberFormatThatTheSenderEnteredIsInvalid";
        public const string NumberIsSmallerThanMinimumLimit = "numberIsSmallerThanMinimumLimit";
        public const string NumberIsLargerThanMaximumLimit = "numberIsLargerThanMaximumLimit";
        public const string EmailAddressThatTheSenderEnteredIsInvalid = "emailAddressThatTheSenderEnteredIsInvalid";
        public const string UrlThatTheSenderEnteredIsInvalid = "uRLThatTheSenderEnteredIsInvalid";
        public const string TelephoneNumberThatTheSenderEnteredIsInvalid = "telephoneNumberThatTheSenderEnteredIsInvalid";
        public const string DoNotStoreData = "doNotStoreData";
        public const string DemoMode = "demoMode";
        public const string RedirectToPage = "redirectToPage";
        public const string BlockIpAddresses = "blockIPAddresses";
    }

    public static class Submission
    {
        public const string Message = "message";
        public const string SentAt = "dateAndTimeOfAMessage";
    }
}

/// <summary>
///     Values a new form starts with. Keep in step with DEFAULT_VALUES in
///     App_Plugins/UFormKit/src/uformkit-defaults.context.ts, which seeds forms created in the backoffice.
/// </summary>
public static class UFormKitFormDefaults
{
    public const string Template =
        "<div> Your name\r\n    [text* your-name] </div>\r\n\r\n<div> Your email\r\n    [email* your-email] </div>\r\n\r\n<div> Subject\r\n    [text* your-subject] </div>\r\n\r\n<div> Your message (optional)\r\n    [textarea your-message] </div>\r\n\r\n[submit \"Submit\"]";

    /// <summary>Mail values that reference the starter template's fields; only applied with <see cref="Template" />.</summary>
    public static readonly IReadOnlyDictionary<string, string> StarterMail = new Dictionary<string, string>
    {
        [UFormKitAliases.Form.Subject] = "[your-subject]",
        [UFormKitAliases.Form.ReplyTo] = "[your-email]",
        [UFormKitAliases.Form.MessageBody] = "From: [your-name] [your-email]\r\nSubject: [your-subject]\r\n\r\nMessage Body:\r\n[your-message]\r\n",
    };

    public static readonly IReadOnlyDictionary<string, string> Messages = new Dictionary<string, string>
    {
        [UFormKitAliases.Form.SendersMessageSuccess] = "Thank you for your message. It has been sent.",
        [UFormKitAliases.Form.SendersMessageFailedToSend] = "There was an error trying to send your message. Please try again later.",
        [UFormKitAliases.Form.ValidationErrorsOccurred] = "One or more fields have an error. Please check and try again.",
        [UFormKitAliases.Form.ThereAreTermsThatTheSenderMustAccept] = "You must accept the terms and conditions before sending your message.",
        [UFormKitAliases.Form.ThereIsAFieldThatTheSenderMustFillIn] = "The field is required.",
        [UFormKitAliases.Form.ThereIsAFieldWithInputThatIsLongerThanTheMaximumAllowedLength] = "The field is too long.",
        [UFormKitAliases.Form.ThereIsAFieldWithInputThatIsShorterThanTheMinimumAllowedLength] = "The field is too short.",
        [UFormKitAliases.Form.UploadingAFileFailsForAnyReason] = "There was an unknown error uploading the file.",
        [UFormKitAliases.Form.UploadedFileIsNotAllowedForFileType] = "You are not allowed to upload files of this type.",
        [UFormKitAliases.Form.UploadedFileIsTooLarge] = "The file is too big.",
        [UFormKitAliases.Form.DateFormatThatTheSenderEnteredIsInvalid] = "The date format is incorrect.",
        [UFormKitAliases.Form.DateIsEarlierThanMinimumLimit] = "The date is before the earliest one allowed.",
        [UFormKitAliases.Form.DateIsLaterThanMaximumLimit] = "The date is after the latest one allowed.",
        [UFormKitAliases.Form.NumberFormatThatTheSenderEnteredIsInvalid] = "The number format is invalid.",
        [UFormKitAliases.Form.NumberIsSmallerThanMinimumLimit] = "The number is smaller than the minimum allowed.",
        [UFormKitAliases.Form.NumberIsLargerThanMaximumLimit] = "The number is larger than the maximum allowed.",
        [UFormKitAliases.Form.EmailAddressThatTheSenderEnteredIsInvalid] = "The e-mail address entered is invalid.",
        [UFormKitAliases.Form.UrlThatTheSenderEnteredIsInvalid] = "The URL is invalid.",
        [UFormKitAliases.Form.TelephoneNumberThatTheSenderEnteredIsInvalid] = "The telephone number is invalid.",
    };
}
