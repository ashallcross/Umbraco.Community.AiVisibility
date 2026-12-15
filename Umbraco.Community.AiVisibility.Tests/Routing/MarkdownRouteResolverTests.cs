using NSubstitute;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Routing;
using Umbraco.Community.AiVisibility.Routing;

namespace Umbraco.Community.AiVisibility.Tests.Routing;

/// <summary>
/// Pins <see cref="MarkdownRouteResolver.ToResolution"/>: Umbraco's last-chance
/// 404 finder (and redirect rules) hand back content with a non-2xx status, which
/// must not be served as a 200 Markdown page.
/// </summary>
[TestFixture]
public class MarkdownRouteResolverTests
{
    private static IPublishedRequest Request(IPublishedContent? content, int? status)
    {
        var request = Substitute.For<IPublishedRequest>();
        request.PublishedContent.Returns(content);
        request.ResponseStatusCode.Returns(status);
        request.Culture.Returns("en-gb");
        return request;
    }

    [Test]
    public void NullRequest_IsNotFound()
        => Assert.That(MarkdownRouteResolver.ToResolution(null).Content, Is.Null);

    [Test]
    public void NoContent_IsNotFound()
        => Assert.That(MarkdownRouteResolver.ToResolution(Request(null, null)).Content, Is.Null);

    [Test]
    public void ContentWith404Status_IsNotFound()
    {
        var resolution = MarkdownRouteResolver.ToResolution(
            Request(Substitute.For<IPublishedContent>(), 404));

        Assert.That(resolution.Content, Is.Null);
    }

    [TestCase(301)]
    [TestCase(302)]
    public void ContentWithRedirectStatus_IsNotFound(int status)
    {
        var resolution = MarkdownRouteResolver.ToResolution(
            Request(Substitute.For<IPublishedContent>(), status));

        Assert.That(resolution.Content, Is.Null);
    }

    [TestCase(null)]
    [TestCase(200)]
    public void ContentWithOkOrUnsetStatus_IsFound(int? status)
    {
        var content = Substitute.For<IPublishedContent>();

        var resolution = MarkdownRouteResolver.ToResolution(Request(content, status));

        Assert.That(resolution.Content, Is.SameAs(content));
        Assert.That(resolution.Culture, Is.EqualTo("en-gb"));
    }
}
