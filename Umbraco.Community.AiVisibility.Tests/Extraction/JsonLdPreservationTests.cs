using AngleSharp.Html.Parser;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Umbraco.Community.AiVisibility.Configuration;
using Umbraco.Community.AiVisibility.Extraction;

namespace Umbraco.Community.AiVisibility.Tests.Extraction;

[TestFixture]
public class JsonLdPreservationTests
{
    private const string OrgJsonLd = "{\"@context\":\"https://schema.org\",\"@type\":\"Organization\",\"name\":\"Acme\"}";
    private const string ArticleJsonLd = "{\"@context\":\"https://schema.org\",\"@type\":\"Article\",\"headline\":\"Hello\"}";

    private static string Page(string head = "", string body = "<h1>Real heading</h1><p>Real body</p>") =>
        $"<!DOCTYPE html><html><head><title>Doc</title>{head}</head><body><main>{body}</main></body></html>";

    private static string LdScript(string json, string type = "application/ld+json") =>
        $"<script type=\"{type}\">{json}</script>";

    [Test]
    public void Found_OriginalFiveParameterSignature_StillExists()
    {
        // Custom IMarkdownContentExtractor implementations compiled against the five-parameter
        // Found bind to that exact signature; removing it would throw MissingMethodException at run time.
        var method = typeof(MarkdownExtractionResult).GetMethod(
            nameof(MarkdownExtractionResult.Found),
            new[] { typeof(string), typeof(Guid), typeof(string), typeof(DateTime), typeof(string) });

        Assert.That(method, Is.Not.Null);
        var result = (MarkdownExtractionResult)method!.Invoke(
            null, new object[] { "# x\n", Guid.NewGuid(), "en-GB", DateTime.UtcNow, "https://example.test/" })!;
        Assert.That(result.JsonLd, Is.Null);
    }

    [Test]
    public async Task Disabled_ByDefault_StripsJsonLdAndReturnsNone()
    {
        var result = await ExtractAsync(Page(head: LdScript(OrgJsonLd)), preserveJsonLd: false);

        Assert.That(result.Status, Is.EqualTo(MarkdownExtractionStatus.Found));
        Assert.That(result.JsonLd, Is.Null);
        Assert.That(result.Markdown, Does.Not.Contain("schema.org"));
        Assert.That(new AiVisibilitySettings().PreserveJsonLd, Is.False);
    }

    [Test]
    public async Task Enabled_CollectsJsonLdFromHeadAndBody_OnePerLine_KeepsItOutOfTheBodyMarkdown()
    {
        var html = Page(head: LdScript(OrgJsonLd), body: "<h1>Real heading</h1>" + LdScript(ArticleJsonLd));

        var result = await ExtractAsync(html, preserveJsonLd: true);

        Assert.That(result.JsonLd, Is.EqualTo(OrgJsonLd + "\n" + ArticleJsonLd));
        // Body Markdown (what /llms.txt and /llms-full.txt embed) never contains it.
        Assert.That(result.Markdown, Does.Not.Contain("schema.org"));
        Assert.That(result.Markdown, Does.Contain("Real heading"));
    }

    [Test]
    public async Task Enabled_OtherScriptsStillStripped_AndOnlyJsonLdMediaTypeKept()
    {
        var html = Page(head:
            LdScript(OrgJsonLd, type: "APPLICATION/LD+JSON; charset=utf-8")
            + LdScript("{\"not\":\"ld\"}", type: "application/json")
            + "<script>console.log('hidden')</script>");

        var result = await ExtractAsync(html, preserveJsonLd: true);

        Assert.That(result.JsonLd, Is.EqualTo(OrgJsonLd));
        Assert.That(result.Markdown, Does.Not.Contain("console.log"));
    }

    [Test]
    public async Task Enabled_SkipsJsonLdInsideDataLlmsIgnore_AndEmptyScripts()
    {
        var html = Page(
            head: LdScript("   "),
            body: "<h1>Real heading</h1><div data-llms-ignore>" + LdScript(ArticleJsonLd) + "</div>" + LdScript(OrgJsonLd));

        var result = await ExtractAsync(html, preserveJsonLd: true);

        Assert.That(result.JsonLd, Is.EqualTo(OrgJsonLd));
    }

    [Test]
    public async Task Enabled_PageWithoutJsonLd_ReturnsNone()
    {
        var result = await ExtractAsync(Page(), preserveJsonLd: true);

        Assert.That(result.Status, Is.EqualTo(MarkdownExtractionStatus.Found));
        Assert.That(result.JsonLd, Is.Null);
    }

    [Test]
    public void Append_AddsFencedJsonBlockAfterBody()
    {
        var combined = JsonLdBlock.Append("# Title\n\nBody\n", OrgJsonLd);

        Assert.That(combined, Is.EqualTo("# Title\n\nBody\n\n```json\n" + OrgJsonLd + "\n```\n"));
    }

    [Test]
    public void Append_WithNoJsonLd_ReturnsMarkdownUnchanged()
    {
        Assert.That(JsonLdBlock.Append("# Title\n", null), Is.EqualTo("# Title\n"));
        Assert.That(JsonLdBlock.Append("# Title\n", "  "), Is.EqualTo("# Title\n"));
    }

    [Test]
    public void Append_BackticksInsideJson_UseALongerFence()
    {
        var json = "{\"description\":\"use ```code``` here\"}";

        var combined = JsonLdBlock.Append("Body\n", json);

        Assert.That(combined, Does.Contain("\n````json\n" + json + "\n````\n"));
    }

    [Test]
    public async Task Collect_WorksOnAnyParsedDocument()
    {
        using var document = await new HtmlParser().ParseDocumentAsync(Page(head: LdScript(OrgJsonLd)));

        Assert.That(JsonLdBlock.Collect(document), Is.EqualTo(OrgJsonLd));
    }

    private static async Task<MarkdownExtractionResult> ExtractAsync(string html, bool preserveJsonLd)
    {
        var snapshot = Substitute.For<IOptionsSnapshot<AiVisibilitySettings>>();
        snapshot.Value.Returns(new AiVisibilitySettings { PreserveJsonLd = preserveJsonLd });
        var extractor = new DefaultMarkdownContentExtractor(
            pageRenderer: null!,
            regionSelector: new DefaultContentRegionSelector(NullLogger<DefaultContentRegionSelector>.Instance),
            converter: new MarkdownConverter(),
            publishedUrlProvider: null!,
            httpContextAccessor: null!,
            settings: snapshot,
            logger: NullLogger<DefaultMarkdownContentExtractor>.Instance);

        var sourceUri = new Uri("https://example.test/home");
        var meta = new ContentMetadata(
            Title: "Test Page",
            AbsoluteUrl: sourceUri.ToString(),
            UpdatedUtc: new DateTime(2026, 4, 29, 0, 0, 0, DateTimeKind.Utc),
            ContentKey: Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Culture: "en-GB");

        return await extractor.ExtractFromHtmlAsync(html, sourceUri, meta, CancellationToken.None);
    }
}
