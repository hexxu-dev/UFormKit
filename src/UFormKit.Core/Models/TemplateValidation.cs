using System.Collections.Generic;
using System.Linq;

namespace UFormKit.Models
{
    public enum ValidationSeverity
    {
        Error,
        Warning,
        Info,
    }

    public class TemplateValidationInput
    {
        public string? Template { get; set; }
        public string? To { get; set; }
        public string? From { get; set; }
        public string? Subject { get; set; }
        public string? MessageBody { get; set; }
        public string? ReplyTo { get; set; }
        public string? Cc { get; set; }
        public string? Bcc { get; set; }
        public string? FileAttachments { get; set; }

        /// <summary>Report empty to/subject/messageBody as errors (they are mandatory on the form document type).</summary>
        public bool CheckRequiredMailFields { get; set; } = true;
    }

    public class TemplateValidationIssue
    {
        public ValidationSeverity Severity { get; set; }

        /// <summary>Stable machine-readable code, e.g. <c>mail.unknownTag</c>.</summary>
        public string Code { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        /// <summary>Form property the issue belongs to (template, to, subject, messageBody, ...).</summary>
        public string? Field { get; set; }
    }

    public class TemplateValidationResult
    {
        public List<ScannedTag> Tags { get; } = new List<ScannedTag>();

        public List<TemplateValidationIssue> Issues { get; } = new List<TemplateValidationIssue>();

        public bool IsValid => Issues.All(i => i.Severity != ValidationSeverity.Error);

        public void Add(ValidationSeverity severity, string code, string message, string? field) =>
            Issues.Add(new TemplateValidationIssue { Severity = severity, Code = code, Message = message, Field = field });
    }
}
