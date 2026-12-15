using Umbraco.Cms.Core.Routing;
#if !NET10_0
using Umbraco.Cms.Core.Services;
#endif
using Umbraco.Cms.Core.Web;

namespace Umbraco.Community.AiVisibility.Routing;

/// <summary>
/// Default <see cref="IMarkdownRouteResolver"/> wrapping
/// <see cref="IPublishedRouter"/> + <see cref="IUmbracoContextFactory"/>.
/// Idempotent <c>EnsureUmbracoContext</c> reuses any ambient context.
/// </summary>
internal sealed class MarkdownRouteResolver : IMarkdownRouteResolver
{
    private readonly IPublishedRouter _publishedRouter;
    private readonly IUmbracoContextFactory _umbracoContextFactory;
#if !NET10_0
    private readonly IFileService _fileService;
#endif

    public MarkdownRouteResolver(
        IPublishedRouter publishedRouter,
#if NET10_0
        IUmbracoContextFactory umbracoContextFactory)
#else
        IUmbracoContextFactory umbracoContextFactory,
        IFileService fileService)
#endif
    {
        _publishedRouter = publishedRouter;
        _umbracoContextFactory = umbracoContextFactory;
#if !NET10_0
        _fileService = fileService;
#endif
    }

    public async Task<MarkdownRouteResolution> ResolveAsync(
        Uri absoluteUri,
        CancellationToken cancellationToken)
    {
        using var ctxRef = _umbracoContextFactory.EnsureUmbracoContext();
#if NET10_0
        var builder = await _publishedRouter.CreateRequestAsync(absoluteUri);
#else
        var builder = new PublishedRequestBuilder(absoluteUri, _fileService);
#endif
        var routedRequest = await _publishedRouter.RouteRequestAsync(
            builder,
            new RouteRequestOptions(global::Umbraco.Cms.Core.Routing.RouteDirection.Inbound));
        cancellationToken.ThrowIfCancellationRequested();

        return ToResolution(routedRequest);
    }

    /// <summary>
    /// Maps a routed request to a resolution. Umbraco's last-chance 404 finder
    /// returns the configured error page as <c>PublishedContent</c> with a 404
    /// response status, and redirect rules return content with a 3xx status;
    /// neither is a real page, so both resolve to not-found (a 200 here would
    /// be a soft 404 for crawlers).
    /// </summary>
    internal static MarkdownRouteResolution ToResolution(IPublishedRequest? routedRequest)
    {
        if (routedRequest?.PublishedContent is null)
        {
            return MarkdownRouteResolution.NotFound();
        }

        var status = routedRequest.ResponseStatusCode;
        if (status is int code && (code == 404 || (code >= 300 && code < 400)))
        {
            return MarkdownRouteResolution.NotFound();
        }

        return MarkdownRouteResolution.Found(
            routedRequest.PublishedContent,
            routedRequest.Culture);
    }
}
