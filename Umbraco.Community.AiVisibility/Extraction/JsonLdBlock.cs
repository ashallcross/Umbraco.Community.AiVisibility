using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace Umbraco.Community.AiVisibility.Extraction;

/// <summary>
/// Collects JSON-LD from a rendered page and formats it for the per-page Markdown response.
/// Only used when <c>AiVisibility:PreserveJsonLd</c> is enabled.
/// </summary>
internal static partial class JsonLdBlock
{
    private const string JsonLdMediaType = "application/ld+json";

    /// <summary>
    /// Collect the text of every <c>&lt;script type="application/ld+json"&gt;</c> in the document
    /// (including <c>&lt;head&gt;</c>), trimmed, one per line. Scripts inside a
    /// <c>data-llms-ignore</c> element and empty scripts are skipped. Returns <c>null</c> when there is
    /// none. Must run before the strip pass, which removes every <c>&lt;script&gt;</c>.
    /// </summary>
    public static string? Collect(IDocument document)
    {
        var blocks = new List<string>();
        foreach (var script in document.QuerySelectorAll("script[type]"))
        {
            // Tolerate parameters and casing, e.g. `application/ld+json; charset=utf-8`.
            var type = script.GetAttribute("type")?.Split(';')[0].Trim();
            if (!string.Equals(type, JsonLdMediaType, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (script.Closest("[data-llms-ignore]") is not null)
            {
                continue;
            }

            var text = script.TextContent?.Trim();
            if (!string.IsNullOrEmpty(text))
            {
                blocks.Add(text);
            }
        }

        return blocks.Count == 0 ? null : string.Join("\n", blocks);
    }

    /// <summary>
    /// Append <paramref name="jsonLd"/> to <paramref name="markdown"/> as a fenced <c>json</c> block
    /// separated by a blank line. The fence is longer than any backtick run inside the JSON, so
    /// string values containing backticks cannot close the block early.
    /// </summary>
    public static string Append(string markdown, string? jsonLd)
    {
        if (string.IsNullOrWhiteSpace(jsonLd))
        {
            return markdown;
        }

        var longestRun = 0;
        foreach (Match run in BacktickRun().Matches(jsonLd))
        {
            longestRun = Math.Max(longestRun, run.Length);
        }

        var fence = new string('`', Math.Max(3, longestRun + 1));
        var separator = markdown.EndsWith('\n') ? "\n" : "\n\n";
        return $"{markdown}{separator}{fence}json\n{jsonLd}\n{fence}\n";
    }

    [GeneratedRegex("`+")]
    private static partial Regex BacktickRun();
}
