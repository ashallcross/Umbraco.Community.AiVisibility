namespace Umbraco.Community.AiVisibility.Extraction;

/// <summary>
/// Discriminated outcome of <see cref="IMarkdownContentExtractor.ExtractAsync"/>.
/// One of two states — <see cref="MarkdownExtractionStatus.Found"/> (success) or
/// <see cref="MarkdownExtractionStatus.Error"/> (render or extraction failed).
///
/// <para>
/// Story 1.2 dropped <c>NotFound</c> from the public surface: route resolution now
/// happens in <see cref="Controllers.MarkdownController"/> before the extractor is
/// invoked, so the extractor never sees an unresolved route.
/// </para>
/// </summary>
public sealed record MarkdownExtractionResult
{
    private MarkdownExtractionResult(MarkdownExtractionStatus status)
    {
        Status = status;
    }

    public MarkdownExtractionStatus Status { get; }

    public string? Markdown { get; private init; }
    public Guid? ContentKey { get; private init; }
    public string? Culture { get; private init; }
    public DateTime? UpdatedUtc { get; private init; }
    public string? SourceUrl { get; private init; }

    /// <summary>
    /// Raw JSON-LD collected from the rendered page when
    /// <see cref="Configuration.AiVisibilitySettings.PreserveJsonLd"/> is enabled; scripts are joined
    /// one per line. Kept separate from <see cref="Markdown"/> so manifests built from the body
    /// (<c>/llms.txt</c>, <c>/llms-full.txt</c>) never contain it; the per-page response writer appends
    /// it as a fenced <c>json</c> block. <c>null</c> when disabled or the page has none.
    /// </summary>
    public string? JsonLd { get; private init; }

    public Exception? Error { get; private init; }

    public static MarkdownExtractionResult Found(
        string markdown,
        Guid contentKey,
        string culture,
        DateTime updatedUtc,
        string sourceUrl)
        => Found(markdown, contentKey, culture, updatedUtc, sourceUrl, jsonLd: null);

    /// <summary>
    /// <see cref="Found(string, Guid, string, DateTime, string)"/> with the page's JSON-LD (see
    /// <see cref="JsonLd"/>). A separate overload rather than an optional parameter, so custom
    /// extractors compiled against the five-parameter signature keep binding to it.
    /// </summary>
    public static MarkdownExtractionResult Found(
        string markdown,
        Guid contentKey,
        string culture,
        DateTime updatedUtc,
        string sourceUrl,
        string? jsonLd)
        => new(MarkdownExtractionStatus.Found)
        {
            Markdown = markdown,
            ContentKey = contentKey,
            Culture = culture,
            UpdatedUtc = updatedUtc,
            SourceUrl = sourceUrl,
            JsonLd = jsonLd,
        };

    public static MarkdownExtractionResult Failed(
        Exception error,
        string? sourceUrl,
        Guid? contentKey)
        => new(MarkdownExtractionStatus.Error)
        {
            Error = error,
            SourceUrl = sourceUrl,
            ContentKey = contentKey,
        };
}

public enum MarkdownExtractionStatus
{
    Found,
    Error,
}
