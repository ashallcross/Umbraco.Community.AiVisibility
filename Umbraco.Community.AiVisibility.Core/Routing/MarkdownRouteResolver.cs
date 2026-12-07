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

        if (routedRequest?.PublishedContent is null)
        {
            return MarkdownRouteResolution.NotFound();
        }

        return MarkdownRouteResolution.Found(
            routedRequest.PublishedContent,
            routedRequest.Culture);
    }
}
