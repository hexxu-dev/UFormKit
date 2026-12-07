using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UFormKit.Models;

namespace UFormKit.Helpers
{
    public static class TagScanner
    {
        /// <summary>The form tag types the front end renders; anything else in brackets is shown as text.</summary>
        public static readonly IReadOnlyList<string> TagNames = new[] { "text", "email", "url", "tel", "number", "range", "date", "textarea", "select", "checkbox", "radio", "acceptance", "file", "submit", "hidden", "count" };

        /// <summary>A tag's names and options may only use these characters; anything else must be in a quoted value.</summary>
        private const string AttributePattern = @"^([-+*=0-9a-zA-Z:.!?#$&@_/|% \r\n\t]*?)((?:[\r\n\t ]*""[^""]*""|[\r\n\t ]*'[^']*')*)$";

        /// <summary>
        ///     Whether <see cref="ParseAtts" /> can split a tag's attribute text into names, options and values.
        ///     When it cannot, the whole text becomes one value and the tag has no name.
        /// </summary>
        public static bool CanParseAtts(string text) =>
            Regex.IsMatch(Normalize(text), AttributePattern, RegexOptions.Multiline);

        private static string Normalize(string text) =>
            Regex.Replace(text, "[\x00a0\x200b]+", " ", RegexOptions.Compiled | RegexOptions.Multiline).Trim();

        public static string tagRegex()
        {
            var tagNames = TagNames;

            var tagRegexp = string.Join("|", tagNames.Select(tagName => $"{Regex.Escape(tagName)}|{Regex.Escape(tagName + "*")}"));
            return "(\\[?)"
                + "\\[(" + tagRegexp + ")(?:[\\r\\n\\t ](.*?))?(?:[\\r\\n\\t ](\\/))?\\]"
                + "(?:([^[]*?)\\[\\/\\2\\])?"
                + "(\\]?)";

        }

        public static AttributeResult ParseAtts(string text)
        {
            text = Normalize(text);

            string pattern = AttributePattern;
            AttributeResult atts = new AttributeResult();

            Match match = Regex.Match(text, pattern, RegexOptions.Multiline);

            if (match.Success)
            {
                if (!string.IsNullOrEmpty(match.Groups[1].Value))
                {
                    atts.Options = new List<string>(Regex.Split(match.Groups[1].Value, "[\r\n\t ]+").Select(option => option.Trim()));
                }

                if (!string.IsNullOrEmpty(match.Groups[2].Value))
                {
                    List<string> matchedValues = new List<string>();
                    foreach (Match valueMatch in Regex.Matches(match.Groups[2].Value, @"""[^""]*""|'[^']*'"))
                    {
                        matchedValues.Add(valueMatch.Value);
                    }

                    foreach (var value in matchedValues)
                    {
                        atts.Values.Add(value.Substring(1, value.Length - 2));
                    }
                }
            }
            else
            {
                atts.Values.Add(text);
            }

            return atts;
        }

        public static ScannedTag PopulateTag(Match matches)
        {
            string tagType = matches.Groups[2].Value;
            string tagBasetype = tagType.Trim('*');
            var attr = ParseAtts(matches.Groups[3].Value);

            var scannedTag = new ScannedTag();
            scannedTag.Type = tagType;
            scannedTag.BaseType = tagBasetype;
            scannedTag.RawName = attr.Options.Any() ? attr.Options.First() : "";
            scannedTag.Name = scannedTag.RawName.Replace(".", "_");
            scannedTag.Options = attr.Options;
            scannedTag.RawValues = attr.Values;
            scannedTag.Values = scannedTag.RawValues;
            scannedTag.Labels = scannedTag.Values;
            scannedTag.Values = scannedTag.Values.Select(value => value.Trim()).ToList();
            scannedTag.Labels = scannedTag.Labels.Select(label => label.Trim()).ToList();
            string content = matches.Groups[5].Value.Trim();
            content = Regex.Replace(content, @"<br[\r\n\t ]*\/?>$", string.Empty, RegexOptions.Multiline);
            scannedTag.Content = content;

            return scannedTag;
        }
    }
}
