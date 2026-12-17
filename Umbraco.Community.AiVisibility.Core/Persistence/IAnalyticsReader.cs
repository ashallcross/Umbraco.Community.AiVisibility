using Umbraco.Community.AiVisibility.Persistence.Entities;
using NPoco;

namespace Umbraco.Community.AiVisibility.Persistence;

/// <summary>
/// Story 5.2 — testability seam for the AI Traffic dashboard's read path.
/// Wraps the three NPoco queries (paged rows, GROUP-BY classification
/// counts, single-row aggregate) behind an interface so the controller can
/// be unit-tested without mocking the concrete <c>NPoco.Database</c> class
/// (whose <c>Page&lt;T&gt;</c> / <c>Fetch&lt;T&gt;</c> methods are not on the
/// <see cref="IDatabase"/> interface and therefore can't be intercepted by
/// NSubstitute).
/// </summary>
/// <remarks>
/// <para>
/// <b>NOT a documented extension point in v1.</b> Story 5.2's "What NOT to
/// Build" section defers the pluggable read seam to v1.1+ pending
/// real-adopter demand; this interface exists for testability, not as an
/// advertised seam. Adopters who replace <c>IRequestLog</c> with a
/// non-DB sink (App Insights, Serilog, etc.) ship their own dashboards
/// against their own sinks rather than substituting this reader.
/// </para>
/// <para>
/// The default implementation (<see cref="DefaultAnalyticsReader"/>) is
/// <see langword="internal"/> — adopter substitutions cannot delegate to it.
/// </para>
/// <para>
/// All methods open an Infrastructure-flavour
/// <see cref="Umbraco.Cms.Infrastructure.Scoping.IScopeProvider"/> scope
/// at <see cref="System.Data.IsolationLevel.ReadCommitted"/> for stable
/// reads against concurrent inserts from Story 5.1's drainer.
/// </para>
/// </remarks>
public interface IAnalyticsReader
{
    /// <summary>
    /// Returns one page of <see cref="RequestLogEntry"/> rows
    /// matching <paramref name="from"/> ≤ createdUtc &lt; <paramref name="to"/>
    /// and (when non-empty) restricted to the supplied
    /// <paramref name="filterClasses"/>. Ordering is
    /// <c>createdUtc DESC, id DESC</c> for stable pagination.
    /// </summary>
    Page<RequestLogEntry> ReadRequestsPage(
        DateTime from,
        DateTime to,
        IReadOnlyList<string> filterClasses,
        int page,
        int pageSize);

    /// <summary>
    /// Returns one entry per distinct UA classification in
    /// <paramref name="from"/> ≤ createdUtc &lt; <paramref name="to"/>
    /// with the row count, ordered by descending count then ascending name.
    /// </summary>
    IReadOnlyList<AnalyticsClassificationRow> ReadClassifications(DateTime from, DateTime to);

    /// <summary>
    /// Returns the single-row aggregate (count + first-seen + last-seen)
    /// for <paramref name="from"/> ≤ createdUtc &lt; <paramref name="to"/>.
    /// On an empty result set the row's count is zero and timestamps are
    /// <c>null</c>.
    /// </summary>
    AnalyticsSummaryRow ReadSummary(DateTime from, DateTime to);

    /// <summary>
    /// Most requested pages in the range, most hits first. Rows are grouped by
    /// content key and culture, so the <c>.md</c> and <c>Accept</c>-negotiated
    /// requests for one page count together. The manifests have no content key
    /// and are grouped by path.
    /// </summary>
    IReadOnlyList<AnalyticsTopPageRow> ReadTopPages(
        DateTime from,
        DateTime to,
        IReadOnlyList<string> filterClasses,
        string? botName,
        int take);

    /// <summary>Hits per known crawler or AI tool in the range, most hits first.</summary>
    IReadOnlyList<AnalyticsBotRow> ReadBots(
        DateTime from,
        DateTime to,
        IReadOnlyList<string> filterClasses,
        int take);
}

// Note: AnalyticsClassificationRow + AnalyticsSummaryRow live in
// Umbraco.Community.AiVisibility.Persistence/LlmsAnalyticsRows.cs (Story 5.2 Spec Drift Note
// #3 — moved out of Controllers/Backoffice to honour the Persistence ←
// Controllers folder dependency boundary once they became reader return
// types). They're public projection POCOs (NPoco's reflection-driven
// materialiser needs public access). The interface above is also `public`
// (Spec Drift Note #6 — required by C# inconsistent-accessibility with the
// public controller ctor); DefaultAnalyticsReader stays `internal sealed`
// so adopter substitutions cannot delegate to the default impl.
