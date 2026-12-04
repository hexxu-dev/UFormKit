using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UFormKit.Models;

namespace UFormKit.Helpers
{
    /// <summary>
    ///     Static checks on a form template and the mail settings that reference its fields.
    ///     Mirrors what the front end does at runtime (TagScanner + mail-tag replacement), so a
    ///     problem reported here is a problem a visitor or the mail recipient would hit.
    /// </summary>
    public static class TemplateValidator
    {
        /// <summary>Mail tags the controller replaces itself, independent of the form fields.</summary>
        public static readonly IReadOnlyCollection<string> SpecialMailTags = new[]
        {
            "_remote_ip", "_user_agent", "_date", "_time", "_url",
        };

        // A mail tag is a bracketed token without whitespace: [your-name], [_date].
        private static readonly Regex MailTagRegex = new Regex(@"\[([^\[\]\s""']+)\]", RegexOptions.Compiled);

        public static IReadOnlyList<ScannedTag> ScanTags(string? template)
        {
            var regex = new Regex(TagScanner.tagRegex());
            return regex.Matches(template ?? string.Empty)
                .Cast<Match>()
                .Select(TagScanner.PopulateTag)
                .ToList();
        }

        public static TemplateValidationResult Validate(TemplateValidationInput input)
        {
            var result = new TemplateValidationResult();
            var tags = ScanTags(input.Template);
            result.Tags.AddRange(tags);

            if (string.IsNullOrWhiteSpace(input.Template))
            {
                result.Add(ValidationSeverity.Error, "template.empty", "The form template is empty.", "template");
                return result;
            }

            if (tags.Count == 0)
            {
                result.Add(ValidationSeverity.Error, "template.noTags", "The form template contains no form tags such as [text* your-name].", "template");
            }

            if (!tags.Any(t => t.BaseType == TagType.Submit))
            {
                result.Add(ValidationSeverity.Warning, "template.noSubmit", "The form template has no [submit] tag, so visitors cannot send the form.", "template");
            }

            // Every field except submit needs a name; count shares its textarea's name.
            foreach (var tag in tags.Where(t => t.BaseType != TagType.Submit && string.IsNullOrEmpty(t.RawName)))
            {
                result.Add(ValidationSeverity.Error, "tag.missingName", $"A [{tag.Type}] tag has no name. Add one, for example [{tag.Type} field-name].", "template");
            }

            var fieldTags = tags
                .Where(t => t.BaseType != TagType.Submit && t.BaseType != TagType.Count && !string.IsNullOrEmpty(t.RawName))
                .ToList();

            foreach (var group in fieldTags.GroupBy(t => t.RawName).Where(g => g.Count() > 1))
            {
                result.Add(ValidationSeverity.Error, "tag.duplicateName", $"The field name '{group.Key}' is used by {group.Count()} tags. Field names must be unique.", "template");
            }

            foreach (var count in tags.Where(t => t.BaseType == TagType.Count && !string.IsNullOrEmpty(t.RawName)))
            {
                if (!fieldTags.Any(t => t.RawName == count.RawName && (t.BaseType == TagType.Textarea || t.BaseType == TagType.Text)))
                {
                    result.Add(ValidationSeverity.Warning, "tag.countWithoutTarget", $"[count {count.RawName}] has no text or textarea field named '{count.RawName}' to count.", "template");
                }
            }

            foreach (var tag in tags.Where(t => (t.BaseType == TagType.Select || t.BaseType == TagType.Checkbox || t.BaseType == TagType.Radio) && t.Labels.Count == 0))
            {
                result.Add(ValidationSeverity.Warning, "tag.noOptions", $"[{tag.Type} {tag.RawName}] has no options. Add quoted values, for example \"Option 1\" \"Option 2\".", "template");
            }

            foreach (var tag in tags.Where(t => t.BaseType == TagType.Hidden && t.Values.Count == 0))
            {
                result.Add(ValidationSeverity.Warning, "tag.hiddenNoValue", $"[hidden {tag.RawName}] has no value.", "template");
            }

            var fieldNames = new HashSet<string>(fieldTags.Select(t => t.RawName), StringComparer.Ordinal);
            CheckMailFields(input, fieldNames, result);
            CheckAttachments(input, tags, result);

            var usedInBody = MailTagsIn(input.MessageBody);
            foreach (var name in fieldNames.Where(n => !usedInBody.Contains(n)))
            {
                var tag = fieldTags.First(t => t.RawName == name);
                if (tag.BaseType == TagType.File)
                {
                    continue; // files travel as attachments, not body text
                }

                result.Add(ValidationSeverity.Info, "mail.fieldNotInBody", $"The field '{name}' is not used in the message body, so its value is not included in the email.", "messageBody");
            }

            return result;
        }

        private static void CheckMailFields(TemplateValidationInput input, HashSet<string> fieldNames, TemplateValidationResult result)
        {
            var mailFields = new (string Field, string? Value, bool Required)[]
            {
                ("to", input.To, input.CheckRequiredMailFields),
                ("from", input.From, false),
                ("subject", input.Subject, input.CheckRequiredMailFields),
                ("messageBody", input.MessageBody, input.CheckRequiredMailFields),
                ("replyTo", input.ReplyTo, false),
                ("cc", input.Cc, false),
                ("bcc", input.Bcc, false),
            };

            foreach (var (field, value, required) in mailFields)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    if (required)
                    {
                        result.Add(ValidationSeverity.Error, "mail.required", $"'{field}' is empty. The form cannot send email without it.", field);
                    }

                    continue;
                }

                foreach (var name in MailTagsIn(value))
                {
                    if (!fieldNames.Contains(name) && !SpecialMailTags.Contains(name))
                    {
                        result.Add(ValidationSeverity.Warning, "mail.unknownTag", $"'{field}' uses the mail tag [{name}], but the form has no field with that name. It will be sent as literal text.", field);
                    }
                }
            }
        }

        private static void CheckAttachments(TemplateValidationInput input, IReadOnlyList<ScannedTag> tags, TemplateValidationResult result)
        {
            if (string.IsNullOrWhiteSpace(input.FileAttachments))
            {
                return;
            }

            var fileFields = new HashSet<string>(tags.Where(t => t.BaseType == TagType.File).Select(t => t.RawName));
            foreach (var line in input.FileAttachments!.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
            {
                var match = MailTagRegex.Match(line);
                if (match.Success && match.Value == line && !fileFields.Contains(match.Groups[1].Value))
                {
                    result.Add(ValidationSeverity.Warning, "attachments.unknownField", $"File attachments reference {line}, but the form has no [file] field with that name.", "fileAttachments");
                }
            }
        }

        public static HashSet<string> MailTagsIn(string? text)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text))
            {
                return names;
            }

            foreach (Match match in MailTagRegex.Matches(text))
            {
                names.Add(match.Groups[1].Value);
            }

            return names;
        }
    }
}
