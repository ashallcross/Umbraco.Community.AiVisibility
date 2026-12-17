# Getting started with Umbraco.Community.AiVisibility

Umbraco.Community.AiVisibility exposes Umbraco published content to AI crawlers and large-language-model search engines via per-page Markdown rendering, a `/llms.txt` index, a `/llms-full.txt` bulk export, content negotiation, robots.txt audit, and an AI traffic Backoffice dashboard.

This document covers everything shipping in v1 — the per-page Markdown route + per-page caching with publish-driven invalidation; `Accept: text/markdown` content negotiation; `/llms.txt` and `/llms-full.txt` manifests with hot-path protection (`If-None-Match` / 304 / single-flight) and optional hreflang variants; the Settings doctype + `ISettingsResolver` overlay + per-doctype/per-page exclusion; the **Settings → AI Visibility** dashboard with its Management API for editor-driven configuration; the robots audit Health Check (with build-time AI-bot-list sync + SHA pinning); the AI traffic request log (per-instance drainer running on every node) + the **Settings → AI Traffic** dashboard with date-range + classification filtering; HTTP `Link: rel="alternate"; type="text/markdown"` discoverability headers + optional `<llms-link />` and `<llms-hint />` Razor TagHelpers; and the Cloudflare `Content-Signal` response header (off by default; opt-in per-doctype). See [`README.md`](../README.md) for the at-a-glance feature table.

## Prerequisites

- **.NET 10.0+** — single-target. There is no v9 backport.
- **Umbraco CMS 17 (17.3.2 or later) or 18** — one package covers both and declares `[17.3.2, 19.0.0)`. Umbraco 18 needs package version 1.5.0 or later. Versions 1.3.0 and earlier declare no upper bound but do not run on Umbraco 18.
- **Database** — anything Umbraco supports (SQL Server, Azure SQL, MySQL, PostgreSQL). SQLite is supported in development; production-realistic distributed-job verification needs a real database (see [`architecture.md`](architecture.md) § Production deployment notes for the verification log-line pattern).
- **Node.js ≥ 24.11.1** — only needed if you're rebuilding the bundled JS yourself. The Vite output ships pre-built inside the NuGet package, so adopters do NOT need Node to run the package.
- **Traditional Umbraco install with Razor templates** — required for the Markdown rendering surfaces (`.md` route, `/llms-full.txt`). Sites running Umbraco fully-headless (Delivery API + external frontend on Vercel / Netlify / etc.) get the `/llms.txt` index, robots audit, and Settings dashboard but the Markdown rendering surfaces don't work — full headless support is planned for a later release. See [`headless.md`](headless.md) for the supported-surfaces matrix + workarounds.

> **On Umbraco 13 / .NET 8?** This guide targets the v17 package. The lite SKU `Umbraco.Community.AiVisibility.V13` ships the content surfaces (everything in this guide except the Backoffice dashboards + Management API) as they were at 1.2.x — configure via `appsettings.json` instead of the editor UI. It is **frozen at 1.2.x**: it does not get the v1.3.0 and later changes described here, and it is unsupported from December 2026 (Umbraco 13 end of support). See [`v13-support.md`](v13-support.md) for what differs.

> **Upgrading from a v0.x pre-release install?** See [`configuration.md`](configuration.md) § "Migrating from a pre-v1 install" for the config + envvar rename mapping. The package warns at boot but does NOT honour the legacy `LlmsTxt:` prefix at runtime — you'll fall back to defaults silently otherwise.

## What you get

After installing the package, every published Umbraco page becomes reachable as Markdown via:

```
GET /{path}.md
```

The package renders the page through Umbraco's normal Razor pipeline (no property walking, no template forking), parses the resulting HTML with AngleSharp, picks the main content region, strips boilerplate, absolutifies relative URLs, and converts to GitHub-flavoured Markdown via ReverseMarkdown — with a YAML frontmatter prefix containing `title`, `url`, and `updated`.

## For editors

If you're an editor (not a developer), here's what you'll see in the Backoffice and how to act on it.

### Settings dashboard

The **Settings → AI Visibility** tile is where you tune the package without editing `appsettings.json`. Open it from the Settings section.

- **Site name + summary** — the H1 + blockquote line at the top of `/llms.txt`. If you leave them empty, the package falls back to the matched root content node's name.
- **Excluded doctype aliases** — comma-separated list of doctypes to omit from `/llms.txt`, `/llms-full.txt`, and the per-page `.md` route. Useful for hiding things like login pages or internal redirect doctypes.
- **Per-page exclusion** — every published page now carries an `excludeFromLlmExports` toggle on its content properties. Tick it to remove that single page from all three surfaces; leave it untouched for the default-included behaviour.
- **Saving + propagation** — saves write to the global `aiVisibilitySettings` content node. Hit refresh on `/llms.txt` after Save to verify your change took effect; sub-second propagation is normal.

### AI Traffic dashboard

The **Settings → AI Traffic** tile (second tile under Settings) shows every AI / human / crawler hit by classification. Read-only — there's nothing to configure here, you're just observing.

- **Columns** — timestamp, URL path, content key (short form), culture, UA classification chip, bot name (for example `GPTBot`; a dash for browsers, unknown clients and requests logged before the column existed), referrer host. No query strings, no cookies, no full referrer paths (the package's PII discipline).
- **Top pages** — the 20 most requested pages for the selected dates and classifications. Requests for a page's `.md` URL and `Accept: text/markdown` requests for the page count together.
- **Bots** — hits per known crawler or AI tool. Select one to see only its pages under Top pages; select it again to clear it.
- **Filtering** — pick a date range and tick / untick UA classification chips at the top. Filters apply live; reload happens automatically.
- **Chip colour meanings** — blue (primary) for AI training / search / user-triggered hits, green (positive) for human browsers, amber (warning) for AI deprecated tokens, default grey for crawler-other and unknown UAs.
- **Empty state** — if you see "No requests in this range," the package is logging but no AI traffic has hit your site yet in the date range. The empty-state hint reminds you of the configured retention period (default 90 days) so you don't expect older history that's already been purged.
- **Pagination** — page size matches the configured default (50 by default).

### Robots audit Health Check

The **Settings → Health Checks → AI Visibility — Robots audit** entry warns when your `/robots.txt` blocks AI crawlers you might not want to block (GPTBot, ClaudeBot, PerplexityBot, OAI-SearchBot, etc.).

- **A yellow warning means** an AI bot the package knows about is currently disallowed in your `robots.txt`. The Health Check description lists every match by category (training / search-retrieval / user-triggered / opt-out) with copy-pasteable suggested removal lines.
- **The package never edits your `robots.txt`** — it audits and surfaces, you decide. Copy the suggested removal into your `robots.txt`, redeploy, and re-run the Health Check to confirm the warning clears.
- **Bytespider / Grok caveat** — if the audit flags those tokens, the description notes that they're known to ignore `robots.txt` regardless of what you set. You'll need network-layer or WAF blocking if you actually want to prevent their access.
- **Audited the wrong host?** The audit checks your Umbraco domain bindings and the host you opened the backoffice from. If the backoffice is on a separate host, or the site is behind a CDN, list the public hosts in `AiVisibility:RobotsAuditor:Hosts`. See [`robots-audit.md`](robots-audit.md#which-hosts-are-audited).

### What you DON'T need to do

- **Don't manually edit `/robots.txt` to "fix it" for the package.** The package never touches your `robots.txt`; the Health Check is informational only.
- **Don't worry about telemetry or phone-home.** The package ships zero phone-home, zero analytics-out, zero anything-leaving-your-host. The AI Traffic dashboard reads from your own host DB and never uploads anywhere.
- **Don't worry about cookies, query strings, or user agent strings.** The package classifies UAs against a curated bot list at `aiVisibilityRequestLog` write time, but it never sniffs UAs to gate content (no cloaking) and never stores query strings, cookies, tokens, or session IDs.

## URL forms

Three URL suffix forms map to the same canonical content:

| URL form | Resolves to | Notes |
|---|---|---|
| `/foo.md` | `/foo` content | The canonical form. Use this in links, sitemaps, and `/llms.txt`. |
| `/foo/index.html.md` | `/foo/` content | Spec-compatible form per [llmstxt.org's convention](https://llmstxt.org). Useful if your site already publishes `/foo/index.html`. |
| `/foo/.md` | `/foo/` content | Typographical-artefact form. Accepted for resilience. |

**All three return identical Markdown — no 301 redirect.** This is a deliberate choice over redirecting the alternate forms to a single canonical URL: it's simpler for crawlers, removes a round-trip, and avoids the brittleness of redirect chains for cases where a tool injects an alternate form by mistake. If your tooling needs a single canonical URL form, prefer `/foo.md`.

The `data-llms-content` attribute on a Razor template element overrides the content-region selection chain — it's the killer feature for adopters with unusual layouts. The strip rules drop `<script>`, `<style>`, `<svg>`, `<iframe>`, `<noscript>`, anything with `[hidden]` or `[aria-hidden="true"]`, and any element marked `data-llms-ignore`.

## Caching

An in-memory cache layer wraps per-page Markdown extraction.

### How it works

| What | Detail |
|---|---|
| **Where** | `IAppPolicyCache` via `AppCaches.RuntimeCache` — Umbraco's standard runtime cache. No bespoke layer, no Redis. |
| **Cache key** | `aiv:page:{nodeKey:N}:{host}:{culture}` — `nodeKey` is `IPublishedContent.Key` (Guid), host is the request host lowercased (or `_` if no ambient `HttpContext`), culture is BCP-47 lowercased (or `_` for invariant content). Host segment ensures multi-domain bindings on the same node never collide on a CDN fronting both hosts. |
| **TTL** | Configured by `AiVisibility:CachePolicySeconds`; default `60` seconds. Set to `0` to disable caching. |
| **Invalidation** | `INotificationAsyncHandler<ContentCacheRefresherNotification>` keyed off Umbraco's distributed cache refresher — fires on every load-balanced instance independently when content publishes, moves, or unpublishes. The handler walks branch descendants via `IDocumentNavigationQueryService` for branch-publish events. |
| **Per-instance** | The cache and its node-to-key index are per-process in-memory. Cross-instance invalidation works via the broadcast notification — no Redis or shared state required. |

### HTTP response headers

Successful `.md` responses carry:

- `Cache-Control: public, max-age={CachePolicySeconds}` — `public` because Markdown is stateless.
- `Vary: Accept` — required so downstream caches don't return Markdown to a caller that sent `Accept: text/html`. Now load-bearing: content negotiation means the same canonical URL can return either Markdown or HTML.
- `ETag: "<hash>"` — strong validator computed from `(host + route + culture + contentVersion)`, where `contentVersion` is the page's `IPublishedContent.UpdateDate`. Every successful publish bumps it; multi-domain bindings on the same node produce distinct ETags.
- `X-Markdown-Tokens: <count>` — Cloudflare-convention character-based token estimate.

A `GET` with a matching `If-None-Match: "<etag>"` header returns `304 Not Modified` with no body. The `ETag`, `Cache-Control`, and `Vary` headers stay set on the 304 per RFC 7232.

### Adopter overrides

The caching decorator wraps `IMarkdownContentExtractor` — adopters who replace the extractor entirely (by registering their own `IMarkdownContentExtractor` before our composer runs) get their implementation invoked directly with **no caching** applied. If you want caching with your own extractor, wrap our `CachingMarkdownExtractorDecorator` yourself in your composer.

`CachePolicySeconds=0` short-circuits the TTL to zero; depending on `IAppPolicyCache` semantics this means "do not cache" or "evict immediately" — either way, every request re-renders.

## Accept-header content negotiation

`Accept: text/markdown` content negotiation runs on canonical (non-`.md`) URLs — for AI crawlers that don't append `.md`.

### How it works

```
GET /home
Accept: text/markdown
```

…returns the same Markdown body, ETag, and headers as `GET /home.md`. The middleware reads Umbraco's resolved `IPublishedRequest` from `HttpContext.Features`, calls the same extractor + cache decorator the `.md` route uses, and writes the response through the same writer — so the "byte-identical bodies + same cache entry consulted" guarantee holds by construction.

### Resolution rules

| `Accept` value | Result |
|---|---|
| `text/markdown` | Markdown response |
| `text/markdown,text/html;q=0.9` | Markdown — higher quality wins |
| `text/html,text/markdown;q=0.5` | HTML — higher quality wins |
| `text/markdown,text/html` (q-tied) | Markdown — first listed wins |
| `text/html` | HTML response |
| `*/*` (browser default) | HTML — `*/*` is treated as "no preference" |
| Missing / empty / malformed | HTML |
| `text/markdown;q=0` (explicit refusal) | HTML |

Method gates: only `GET` and `HEAD` negotiate. `POST` / `PUT` / `DELETE` / `PATCH` pass through unchanged. Paths ending in `.md` pass through too — those are owned by the suffix route.

### `Vary: Accept` is added to every response that touches this middleware

Including responses where we don't divert — required so downstream caches and CDNs don't return a stale Markdown body to an HTML caller (or vice versa). The header is appended (not overwritten), and deduped, so it composes safely with adopters' own `Vary` settings.

### Adopter ordering

The middleware runs in `UmbracoPipelineFilter.PostRouting`, after Umbraco's routing middleware (which populates `UmbracoRouteValues`) and before authentication/authorization. Adopters who register their own `UmbracoPipelineFilter` with a `PostRouting` callback that mutates `Accept` (or short-circuits the response) will see their changes win or lose by composer-registration order — `[ComposeAfter(typeof(Umbraco.Community.AiVisibility.Composing.RoutingComposer))]` puts an adopter's filter after ours.

### Why not User-Agent sniffing?

Cloaking. Google's documentation explicitly calls it out as a penalty risk; the package will never ship UA-based delivery. `Accept` header negotiation is the only supported mechanism.

## Customising extraction

Two layered DI seams are exposed for adopters who need to customise extraction. Pick the **lighter** one when you want to keep the rest of the pipeline intact.

### `IContentRegionSelector` — region-only override

Use this when your templates have a non-standard "main content" boundary that the package's default chain — `[data-llms-content]` → `<main>` → `<article>` → `AiVisibility:MainContentSelectors` (configurable list) — does not catch. The default extractor still runs AngleSharp parse, strip-inside-region, URL absolutification, ReverseMarkdown convert, and YAML frontmatter prepend; only the region selection is yours.

```csharp
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Community.AiVisibility.Composing;
using Umbraco.Community.AiVisibility.Extraction;
using Microsoft.Extensions.DependencyInjection;
using AngleSharp.Dom;

[ComposeAfter(typeof(RoutingComposer))]
public sealed class AcmeRegionSelectorComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder) =>
        builder.Services.AddTransient<IContentRegionSelector, AcmeRegionSelector>();
}

internal sealed class AcmeRegionSelector : IContentRegionSelector
{
    public IElement? SelectRegion(IDocument document, IReadOnlyList<string> configuredSelectors)
        => document.QuerySelector("[data-acme-content]")
           ?? document.QuerySelector("main");
}
```

Returning `null` triggers the package's SmartReader fallback. Returning a deliberately empty element (`document.CreateElement("div")`) bypasses the fallback and produces an empty Markdown body — useful for adopters who want explicit "no content" semantics on certain pages.

### `IMarkdownContentExtractor` — full pipeline replacement

Use this when you need a different HTML parser, a different Markdown converter, or radically different extraction logic. The signature is small — one `ExtractAsync(IPublishedContent, string? culture, CancellationToken)` method that returns a `MarkdownExtractionResult`.

```csharp
[ComposeAfter(typeof(RoutingComposer))]
public sealed class AcmeExtractorComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder) =>
        builder.Services.AddTransient<IMarkdownContentExtractor, AcmeExtractor>();
}
```

The package's defaults are registered via `services.TryAddTransient`, so your registration overrides ours without a `services.Remove(...)` step. `[ComposeAfter(typeof(RoutingComposer))]` is recommended but not strictly required: when your composer runs before ours, the package's `TryAddTransient` no-ops against your existing registration — you still win.

**Caching interaction:** when you override `IMarkdownContentExtractor`, the package's caching decorator is **not** wrapped around your implementation. The bypass is logged once at startup as an `Information`-level entry (`Adopter has overridden IMarkdownContentExtractor; skipping caching decorator wrap`). If you want caching with your own extractor, wrap our `CachingMarkdownExtractorDecorator` yourself in your composer.

If you want that bypass log to fire reliably, decorate your composer with `[ComposeBefore(typeof(Umbraco.Community.AiVisibility.Composing.CachingComposer))]` in addition to `[ComposeAfter(typeof(RoutingComposer))]`. Without it, the override still wins (DI's last-registration-wins rule applies) but the log line is non-deterministic.

### Lifetime guidance

Both interfaces are registered as `Transient` by default — the default extractor and selector may hold AngleSharp DOM state across an extraction call. You can register `Singleton` if your implementation is stateless and thread-safe; the DI container respects your declaration. Document the reasoning in your composer when going `Singleton`.

### Quality benchmark fixtures

The package ships [`ExtractionQualityBenchmarkTests`](../Umbraco.Community.AiVisibility.Tests/Extraction/ExtractionQualityBenchmarkTests.cs) — a parameterised NUnit test that iterates `Umbraco.Community.AiVisibility.Tests/Fixtures/Extraction/<scenario>/{input.html, expected.md}` pairs and pins the default extractor's output. Drift fails the test with a unified diff. v0.1 ships four scenarios:

- `clean-core-home` — strip selectors, GFM tables, fenced code, blockquote, image alt-drop, URL absolutification
- `clean-core-blog-list` — BlockList rich content with heading-inside-anchor lift
- `clean-core-blockgrid-cards` — BlockGrid card layout with multi-column grid items
- `clean-core-nested-tables-images` — long-form nested headings, GFM tables, figure/figcaption, `data-llms-ignore`

Adopters who fork the package can extend the catalogue with their own fixture pairs — see [`Fixtures/Extraction/README.md`](../Umbraco.Community.AiVisibility.Tests/Fixtures/Extraction/README.md) for the workflow.

## Reverse proxy / load balancer

The cache key and ETag both include the request host (`HttpContext.Request.Host`) so multi-domain bindings on the same Umbraco node produce distinct cache entries and distinct ETags — preventing a CDN or proxy fronting both hosts from serving siteA's body to siteB clients on a 304 revalidation.

Behind a reverse proxy or load balancer (the typical production topology), `HttpContext.Request.Host` reflects the **internal** host (pod IP, internal hostname) by default — not the public-facing host the client sent. Without forwarded-headers middleware in place, every public host collapses onto the same internal host and the per-host ETag separation degrades to a single shared entry.

**Adopter contract:** if you run behind a reverse proxy or load balancer, configure `app.UseForwardedHeaders(...)` with `ForwardedHeaders.XForwardedHost` (and any other forwarded headers your topology requires) **before** `app.UseUmbraco()` in your `Program.cs`:

```csharp
using Microsoft.AspNetCore.HttpOverrides;

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor
        | ForwardedHeaders.XForwardedProto
        | ForwardedHeaders.XForwardedHost;
    // KnownProxies / KnownNetworks per your environment.
});

var app = builder.Build();
app.UseForwardedHeaders();
app.UseUmbraco()...
```

This is standard ASP.NET Core deployment hygiene; the package does not configure forwarded-headers itself because the trusted-proxy list is environment-specific. If you skip this step, single-domain deployments still work correctly — only the multi-domain per-host ETag/cache separation is affected.

**Loopback rendering does not depend on this.** With the default `RenderStrategy:LoopbackTransport: InMemory` (v1.4+), hijacked pages are rendered inside the app: the request is routed by the page's published URL and copies the visitor's scheme and path base, so the proxy, its certificates and its forwarded headers play no part. Only `LoopbackTransport: Network` sends a real HTTP request to the site's own binding, where the proxy topology matters — see [`LoopbackBaseUrl` — escape hatch](#loopbackbaseurl--escape-hatch).

## Cold-start cost

The first Markdown render of a given template JIT-compiles the Razor view — observed at ~6 seconds against Clean.Core 7.0.5 during the in-process-rendering spike. Subsequent renders are 170–600 ms. **The per-page cache absorbs this from the second hit onwards** — pre-warming on app startup is out of scope for v1.

If first-hit latency matters at deploy time, hit `/your-most-important-pages.md` once after a deployment so the JIT cache (and the package's per-page cache) are warm.

## Rendering strategies for hijacked pages

From v1.1, the package ships a configurable render strategy that handles two distinct Umbraco install shapes: clean templated sites where every view inherits `UmbracoViewPage<TPublishedModel>`, and agency-built sites that hijack the Razor pipeline by subclassing `RenderController` and binding a custom non-`IPublishedContent` view model to the template.

### Why this exists

The package extracts Markdown from the HTML your Razor templates produce. On a clean Umbraco install, the package's renderer invokes Razor in-process with `Model = IPublishedContent` — fast, no HTTP round-trip, no socket cost.

On agency-built sites the same in-process Razor invocation fails. A controller hijack builds a custom view model from the `IPublishedContent` before calling `CurrentTemplate(viewModel)`; the template's `@inherits UmbracoViewPage<TCustomViewModel>` declaration does not accept `IPublishedContent`, and Razor's model-binder throws `ModelBindingException` at bind time. The fix is to issue a loopback request for the canonical published URL — the site's own request pipeline routes it through the full controller pipeline (including the hijack), the controller builds the view model correctly, and the rendered HTML lands in the response body for the package to parse. By default the request never leaves the process (see [Loopback transport](#loopback-transport--in-memory-by-default) below).

Type-introspecting the published content does not work — agency-built sites use bespoke ViewModels with no shared base class, so there's no way to decide which strategy to use without trying one and observing the failure.

### The three modes

| Mode | Behaviour | When to pick |
|---|---|---|
| `Auto` (default) | Try Razor first; on `ModelBindingException`, fall back to a Loopback HTTP round-trip and cache the per-`(ContentTypeAlias, TemplateAlias)` decision for the process lifetime. Subsequent renders of the same tuple skip the wasted Razor attempt. | Clean Umbraco installs (`Razor` strategy always succeeds, no fallback ever fires, zero overhead); mixed sites with hijacks on some doctypes (`Auto` covers both classes — one warning per hijacked tuple per process cold start, then cache-hits forever after). **The default — leave it unless you have a specific reason to pin.** |
| `Razor` | In-process Razor render only. No fallback. Failures surface as 500 with diagnostic logs. | You measured your site, you know every doctype renders cleanly under `UmbracoViewPage<TPublishedModel>`, you want to remove any possibility of HTTP loopback overhead. |
| `Loopback` | Skip the Razor attempt; always issue an HTTP loopback round-trip. | You measured your site, you know every doctype hijacks the Razor pipeline, you want to skip the wasted Razor attempt + one-time fallback warning per tuple. |

### Adopter guidance

```jsonc
{
  "AiVisibility": {
    "RenderStrategy": {
      "Mode": "Auto"  // or "Razor" or "Loopback"
    }
  }
}
```

The full key reference lives in [`configuration.md`](configuration.md#aivisibilityrenderstrategy--page-rendering-for-hijacked-content). Mode is read live via `IOptionsMonitor` so flipping it in `appsettings.json` takes effect on the next render with no restart.

#### Loopback transport — in memory by default

By default (`RenderStrategy:LoopbackTransport: InMemory`) the loopback request runs through the site's own ASP.NET Core pipeline inside the process. No socket is opened, so TLS certificates, firewalls, App Service access restrictions, reverse proxies, Application Gateways and WAFs play no part. It works the same on Kestrel and on Azure App Service in-process (IIS) hosting, and needs no per-site configuration: the `Host` header comes from the page's published URL, so every domain of a multisite install is routed as a visitor's request would be.

Each loopback request gets its own `HttpContext` and request scope and runs on a clean execution context, so the visitor's `IHttpContextAccessor.HttpContext` is left untouched. The scheme and path base come from the visitor's request (after forwarded headers), so when the render happens inside a visitor's request — as it does for `.md`, `Accept: text/markdown` and `/llms-full.txt` — HTTPS-redirect rules don't turn it into a 3xx. Code of your own that renders outside a request has no visitor to copy from, so the inner request is plain `http`; on a site that redirects to HTTPS, use `LoopbackTransport: Network` for that case. Because the path base is copied too, the in-memory transport works for sites hosted under a path base, which the network transport does not support.

To send a real HTTP request to the site instead — the only behaviour in v1.3.0 and earlier — set the transport to `Network`:

```jsonc
{
  "AiVisibility": {
    "RenderStrategy": {
      "Mode": "Loopback",
      "LoopbackTransport": "Network"
    }
  }
}
```

`LoopbackTransport` is read once, the first time a page is rendered through the loopback; restart the site after changing it.

#### `LoopbackBaseUrl` — escape hatch

Only used with `LoopbackTransport: Network`; the default in-memory transport ignores it. With the network transport, the strategy auto-resolves the loopback transport target from Kestrel's bound addresses (`IServerAddressesFeature`). For containers, reverse-proxy topologies, multi-tenant hosting where Kestrel binds to a non-loopback interface, or sites where autodetection fails, set `RenderStrategy:LoopbackBaseUrl` explicitly:

```jsonc
{
  "AiVisibility": {
    "RenderStrategy": {
      "Mode": "Auto",
      "LoopbackTransport": "Network",
      "LoopbackBaseUrl": "http://127.0.0.1:8080"
    }
  }
}
```

Scheme + authority only — no path component. Malformed values surface as `InvalidOperationException` at the first loopback render attempt (NOT at startup) — adopters pinned to `Razor` mode never hit the resolver and never see the error.

#### Cold-start cost is unchanged

Both `Razor` and `Loopback` strategies invoke the same Razor view engine and pay the same first-render JIT cost (~6s against Clean.Core 7.0.5; observed during the in-process-rendering spike). The per-page cache absorbs this from the second hit onwards. The strategy choice does not affect cold-start latency.

#### `Auto` mode log signal on cold process

On a cold process, `Auto` mode logs exactly one `Warning` per unique hijacked `(ContentTypeAlias, TemplateAlias)` tuple as the fallback fires:

```
PageRenderer: Razor → Loopback fallback fired for {Alias} {ContentKey} {Path}
```

This is expected one-time-per-tuple-per-process signal, not a flood-of-errors — sites with N hijacked doctype/template combinations log N warnings on first reach of each tuple, then go quiet for the lifetime of the process. Subsequent renders of the same tuple cache-hit and skip Razor with no log noise.

#### Redirects and bulk export

The Loopback strategy treats HTTP 3xx responses as render failures. When the package fetches a page's canonical published URL and the response is a redirect (Umbraco HTTPS redirects, Skybrud Redirects, trailing-slash normalisation, etc.), it logs a `PageRenderer: Loopback received non-success` warning and the page is omitted from `/llms-full.txt` and the `.md` route. This is intentional — a redirect indicates the canonical URL should already be the post-redirect form. Sites with many redirect rules will see one warning per redirected page during bulk export of `/llms-full.txt`; that's expected, not a package bug.

#### Member-protected content

Pages flagged via Umbraco's Public Access feature (member-restricted access) are **excluded** from the `.md` route (since v1.1) and from `/llms.txt` and `/llms-full.txt` (since v1.3), regardless of the active `RenderStrategy:Mode`. The `.md` exclusion was a v1.0.x bug fix — previously the renderer would surface the login-redirect HTML as Markdown content; before v1.3 the manifests still listed member-protected pages. The exclusion is independent of strategy choice; pinning `Razor` or `Loopback` does not change this behaviour. Adding, changing or removing a Public Access rule clears the `/llms.txt` and `/llms-full.txt` caches, with no publish needed: the next request to that server reflects it, and on load-balanced setups the other servers pick it up within seconds as they process Umbraco's cache instructions. A browser, CDN or proxy may keep its own copy until the response's `Cache-Control: max-age` runs out.

#### Headless installs

`RenderStrategy:Mode` is only meaningful for traditional Razor-template Umbraco installs. Sites running fully-headless (Delivery API + external frontend on Vercel / Netlify / etc.) cannot use any of the three modes for the `.md` route — the package's renderer needs Razor templates on the same .NET process. See [`headless.md`](headless.md) for the supported-surfaces matrix.

## Conditional GET

From v0.3, both `/llms.txt` and `/llms-full.txt` honour `If-None-Match` and respond with `304 Not Modified` for unchanged manifests. The `ETag` is content-derived (SHA-256 of the manifest body, base64-url-encoded, quoted as a strong validator) and travels alongside the cached body, so cache hits reuse the ETag without re-hashing. AI crawlers that revalidate (most do) save round-trip bytes; first-fetch latency is unchanged.

Per RFC 7232 § 6, `If-None-Match` wins over `If-Modified-Since` — the `/llms.txt` and `/llms-full.txt` endpoints ignore `If-Modified-Since` entirely (manifest cache is keyed by `(host, culture)`, not by timestamp; honouring it would invite stale-content false-positives).

## Hreflang variant suffixes

Set `AiVisibility:Hreflang:Enabled: true` in `appsettings.json` to add sibling-culture variant suffixes to `/llms.txt` links:

```jsonc
{
  "AiVisibility": {
    "Hreflang": { "Enabled": true }
  }
}
```

Off by default (FR25). When enabled, each link is followed by zero-or-more variant suffixes in the form `(culture: /culture/path.md)`, in BCP-47-lexicographic order. Single-culture sites see no change. Use this when adopters operate per-culture sub-paths or sub-domains and want cross-culture linkage discoverable to AI crawlers.

Hreflang is **only** applied to `/llms.txt`. `/llms-full.txt` is a single-culture concatenated dump consumed off-site as a self-contained body keyed to the matched `IDomain` binding; cross-culture variant linkage is meaningless there.

## Settings doctype + Backoffice

From v0.4, the package ships a `AI Visibility Settings` Umbraco document type that editors can use to override site-name, site-summary, and per-doctype exclusion without editing `appsettings.json`. The doctype is created automatically on first boot via Umbraco's `PackageMigrationPlan` pipeline (the package registers `AiVisibilityPackageMigrationPlan`, which runs a `CreateAiVisibilitySettingsDoctype` step that calls `IContentTypeService.Save(...)` imperatively). Re-runs are no-ops — `EnsureSettingsDoctype` skip-checks `IContentTypeService.Get(alias)` before creating anything.

### Where to find it

After install, open Backoffice → Content. Create a new node from the root and pick **AI Visibility Settings**. Fill in:

- **Site name** — the H1 emitted at the top of `/llms.txt`. Empty falls back to the matched root content node's name.
- **Site summary** — the blockquote under the `/llms.txt` H1. Soft-capped at 500 chars (truncated with ellipsis on overflow).
- **Excluded doctype aliases** — one alias per line (or comma/semicolon separated). Pages whose `ContentType.Alias` matches any line are omitted from `/llms.txt`, `/llms-full.txt`, and the `.md` route returns `404`.

### Per-page "Exclude from LLM exports" toggle

To let editors exclude individual pages, attach the **AI Visibility Exclusion (composition)** doctype as a composition to any of your own doctypes (Backoffice → Settings → Document Types → your doctype → Add composition). The composition adds a single boolean property `excludeFromLlmExports` (default `false`). Toggling it `true` on a published page causes:

- `GET /that-page.md` → `404 Not Found`
- The page is omitted from `/llms.txt` and `/llms-full.txt`
- HTML responses for that page are unchanged (the toggle only affects the LLM exports — the public site keeps serving normally)

#### Reusing your own "hide page" property

If your doctypes already have a boolean toggle for hiding pages (for example `hidePage`), list its alias in `appsettings.json` and the package treats it like `excludeFromLlmExports`:

```json
{
  "AiVisibility": {
    "ExclusionPropertyAliases": [ "hidePage" ]
  }
}
```

The configured aliases **add to** `excludeFromLlmExports`, which keeps working. Only a boolean `true` value excludes the page — a text property holding `"1"` or `"true"` does not. If the property varies by culture, each culture's value applies to that culture's requests. The list lives in `appsettings.json` only; the backoffice dashboard doesn't edit it.

#### Where the checkbox appears in the editor

In the v17 package the composition's **LLM exports** group sits inside an **AI Visibility** tab, so on a doctype with its own tabs (for example "Content" and "SEO") the "Exclude from LLM exports" checkbox appears under **AI Visibility** instead of an automatic "Generic" tab. (The frozen v13 package keeps the group at the root of the composition.)

On a doctype that has **no tabs of its own**, adding the composition gives it its first tab, so Umbraco shows that doctype's own groups under a "Generic" tab next to **AI Visibility**. If you'd rather keep the checkbox at the root, open the **AI Visibility Exclusion (composition)** doctype and drag the **LLM exports** group out of the **AI Visibility** tab back to the root (then delete the empty tab). The package won't move it again once you've changed it.

Existing installs are moved into the tab automatically on the first boot after upgrading, but only when:

- the composition is unedited — just the **LLM exports** group holding the single `excludeFromLlmExports` property. Opening and re-saving it in the backoffice without other changes still counts as unedited (the backoffice rebuilds the group's alias from its name, and the move recognises either). A composition you've customised (group renamed in the backoffice, extra properties or groups, already in a tab) is left alone and the reason is logged at Information level.
- no other doctype already has a container aliased `aiVisibility` that is a group rather than a tab, or a container aliased `aiVisibility/llmsTxt` that is a tab rather than a group. If one does, the move is skipped with a Warning naming the doctype; move the group by hand or rename that container.

The property and every page's saved value are kept, so pages already excluded stay excluded. `SkipSettingsDoctype: true` (see [uSync coexistence](#usync-coexistence)) also skips this move, and turning the flag off later does not move the group. uSync users: the move changes the composition's containers, so it shows up as a uSync difference. Export and commit the moved composition from one environment so the other environments import it, rather than letting an older export put the group back; or keep `SkipSettingsDoctype: true` and make the move in uSync yourself.

Cache invalidation is automatic: toggling the bool fires a `RefreshNode` notification that clears the per-page Markdown cache, both manifest caches, and the resolver settings cache for every bound hostname in a single invocation.

### Configuration overlay precedence

The package resolves effective settings in this order:

| Layer | Source | Wins over |
|---|---|---|
| Settings doctype | `AI Visibility Settings` content node properties | appsettings + in-code defaults |
| `appsettings.json` | `AiVisibility:` section | in-code defaults |
| In-code defaults | `AiVisibilitySettings` initialiser | — |

**Per-field**, not all-or-nothing — an empty `siteName` in the doctype falls back to `appsettings.json`'s `AiVisibility:SiteName` (and then the in-code default). Same for `siteSummary`.

The `excludedDoctypeAliases` field is the **union** of `appsettings.json`'s `AiVisibility:ExcludedDoctypeAliases` and the doctype's value — adopters' appsettings entries are never discarded by an editor edit.

### Two-list distinction (don't confuse)

| Field | Scope | Default |
|---|---|---|
| `AiVisibility:ExcludedDoctypeAliases` (top-level) | All routes (`/llms.txt`, `/llms-full.txt`, `.md`) | `[]` |
| `AiVisibility:LlmsFullScope:ExcludedDocTypeAliases` | `/llms-full.txt` only — further narrowing | `["errorPage", "redirectPage"]` |

The `/llms-full.txt` route applies BOTH filters cumulatively (logical AND-NOT). The `/llms.txt` and `.md` routes only apply the top-level list.

### uSync coexistence

If your site uses [uSync](https://github.com/KevinJump/uSync) or `uSync.Complete` to own the schema lifecycle, set:

```jsonc
{
  "AiVisibility": {
    "Migrations": {
      "SkipSettingsDoctype": true
    }
  }
}
```

This skips only the creation of the `AI Visibility Settings` doctype and the `llmsTxtSettingsComposition` per-page exclusion composition (and the later move of the composition's group into the "AI Visibility" tab). The rest of the package migration still runs — in particular the `aiVisibilityRequestLog` table that backs the AI Traffic dashboard is always created. uSync then imports the doctype and composition from the environment that owns them and manages their lifecycle. The resolver still works — it just falls back fully to appsettings when no `AI Visibility Settings` content node exists.

**Caveat:** flipping this flag from `false` to `true` AFTER the migration has already run does NOT remove the doctype from the host DB (Umbraco's plan-state record persists the executed state). To relocate schema ownership to uSync, delete the doctype manually first.

The reverse also holds: flipping the flag from `true` to `false` AFTER the package migration has run with it on does NOT create the doctype or composition retroactively — the skipped step is recorded as executed. Create or import (uSync) them yourself in that case.

### Resolver behaviour at request time

The resolver caches its overlay record at `aiv:settings:{culture}` (host-omitted — see [`docs/multi-site.md` § Single-Settings-node design](multi-site.md#single-settings-node-design-host-omitted-resolver-cache)) with TTL `AiVisibility:SettingsResolverCachePolicySeconds` (default `300s`). Cache invalidation is broadcast-driven via Umbraco's distributed cache refresher — every settings cache entry is dropped on any `ContentCacheRefresherNotification`, just like the manifest caches. If the resolver throws (e.g. an adopter override misbehaves), the controllers fail-open: log a `Warning` and fall back to the `appsettings.json` snapshot (no doctype overlay, no exclusion list from the doctype). Same shape as the hreflang resolver-throw graceful degradation.

### Public extension point

`ISettingsResolver` is a public extension point. Override discipline matches the others:

```csharp
// Override BEFORE our composer runs (any composer with no [ComposeAfter])
builder.Services.AddScoped<ISettingsResolver, MyResolver>();
// Or AFTER our composer
[ComposeAfter(typeof(SettingsComposer))]
public sealed class MyComposer : IComposer
{
    public void Compose(IUmbracoBuilder b)
        => b.Services.AddScoped<ISettingsResolver, MyResolver>();
}
```

**Lifetime: Scoped.** The default impl reads request-scoped `IUmbracoContextAccessor`. Adopters re-registering as `Singleton` will hit a captive-dependency exception on first request. The package's `Compose_StartupValidation_LlmsSettingsResolver_NoCaptiveDependency` test pins the contract using `ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }` — adopter overrides should follow the same discipline.

## Zero-config defaults

From v0.6, every route the package ships works zero-config — no `AiVisibility:` section in `appsettings.json`, no Settings doctype edits required. The in-code defaults in [`AiVisibilitySettings`](../Umbraco.Community.AiVisibility.Core/Configuration/AiVisibilitySettings.cs) produce useful output on a typical Umbraco site as soon as `dotnet add package Umbraco.Community.AiVisibility` finishes. The package never ships an `appsettings.json` snippet — adopters who want to override the defaults add a `AiVisibility:` section to their host's own `appsettings.json` (or its environment-specific overlay).

| Route | Zero-config behaviour |
|---|---|
| `/llms.txt` | `# {root content node Name}` H1 (or `# Site` literal when no root resolves), no blockquote when no `siteSummary` is set, all published pages grouped under a single `## Pages` section |
| `/llms-full.txt` | Whole-site scope (no doctype narrowing), tree-order page emission, 5 MB body cap |
| `GET /{path}.md` | Per-page extracted Markdown (with frontmatter) for any published page; `404` for excluded pages |

### Effective defaults table

| Setting | Default | Source |
|---|---|---|
| `AiVisibility:MaxLlmsFullSizeKb` | `5120` | [`AiVisibilitySettings.cs`](../Umbraco.Community.AiVisibility.Core/Configuration/AiVisibilitySettings.cs) |
| `AiVisibility:CachePolicySeconds` (per-page) | `60` | same |
| `AiVisibility:LlmsTxtBuilder:CachePolicySeconds` | `300` | same |
| `AiVisibility:LlmsTxtBuilder:PageSummaryPropertyAlias` | `"metaDescription"` | same |
| `AiVisibility:LlmsFullBuilder:Order` | `TreeOrder` | same |
| `AiVisibility:LlmsFullBuilder:CachePolicySeconds` | `300` | same |
| `AiVisibility:LlmsFullScope:RootContentTypeAlias` | `null` (whole site) | same |
| `AiVisibility:LlmsFullScope:IncludedDocTypeAliases` | `[]` | same |
| `AiVisibility:LlmsFullScope:ExcludedDocTypeAliases` | `["errorPage", "redirectPage"]` | same |
| `AiVisibility:ExcludedDoctypeAliases` (top-level) | `[]` | same |
| `AiVisibility:ExclusionPropertyAliases` | `[]` | same |
| `AiVisibility:Hreflang:Enabled` | `false` | same |
| `AiVisibility:SettingsResolverCachePolicySeconds` | `300` | same |
| `AiVisibility:Migrations:SkipSettingsDoctype` | `false` | same |

A drift-detection fixture ([`AiVisibilitySettingsDefaultsTests`](../Umbraco.Community.AiVisibility.Tests/Configuration/AiVisibilitySettingsDefaultsTests.cs)) pins every value above; bumping a default in source without updating the fixture fails that test.

### Site name fallback chain

The H1 emitted on `/llms.txt` resolves through the following layers, returning the first non-whitespace value found:

1. Settings doctype `siteName` field (editor-set, via the standard Umbraco content tree or the Backoffice Settings dashboard below)
2. `appsettings.json` `AiVisibility:SiteName` value (developer-set)
3. The matched root `IPublishedContent.Name` (e.g. `"Home"` on a Clean.Core install)
4. The literal sentinel `"Site"` (used only when no root content node resolves at all — greenfield install before any content is created)

Layer 4 also covers the explicit-empty-string case: an editor clearing the `siteName` field falls through to layer 3 (the resolver and builder both treat empty/whitespace as "fall back").

## Backoffice Settings dashboard

From v0.5, the package ships a Backoffice dashboard under **Settings → AI Visibility** that gives editors a form-based view of the same settings the standard Umbraco content tree exposes on the `AI Visibility Settings` node — `siteName`, `siteSummary`, the doctype-alias exclusion list, and a read-only list of the pages kept out of LLM exports (pages with `excludeFromLlmExports` or a configured `ExclusionPropertyAliases` property toggled on, pages of an excluded doctype, and pages protected by Public Access).

The dashboard surfaces exactly the same overlay rules `ISettingsResolver` enforces (Settings node value > appsettings value > in-code default). On first save, if no `AI Visibility Settings` content node exists yet, the dashboard creates one at the root automatically — adopters using uSync to own the doctype lifecycle don't need to pre-create the node before opening the dashboard.

**Permissions.** The dashboard is conditioned on `Umb.Section.Settings`. Editors without Settings-section access don't see the tile (UX-DR4 — graceful no-render). The Management API behind the dashboard (`/umbraco/management/api/v1/aivisibility/settings/...`) is gated by `[Authorize(Policy = AuthorizationPolicies.SectionAccessSettings)]`; calls without Settings access return HTTP 403, calls without any auth return HTTP 401.

**Bearer-token auth.** The dashboard's Management API calls use `UMB_AUTH_CONTEXT.getOpenApiConfiguration()` to obtain a bearer token per call (cookie-only fetches against `/umbraco/management/api/...` return HTTP 401 — the Management API enforces OpenIddict bearer auth, not cookies). Adopters scripting the Management API for CI-driven config (e.g. setting site name from a deploy pipeline) must follow the same pattern.

**Save flow.** Save writes through `IContentService.Save` + `IContentService.Publish`. Umbraco's standard `ContentCacheRefresherNotification` fires; the handler clears `aiv:settings:` so the next `/llms.txt` request sees the new values without manual cache-bust. The dashboard round-trips the published values back into the form.

**Validation.** `siteSummary` is capped at 500 characters (counter shown beneath the textarea); `excludedDoctypeAliases` cannot contain whitespace-only entries or case-insensitive duplicates. The dashboard validates client-side; the server re-validates as defence-in-depth and returns `400 ProblemDetails` for direct API callers that bypass the form.

**Management API surface.**

| Method | Path | Purpose |
|---|---|---|
| `GET` | `/umbraco/management/api/v1/aivisibility/settings/` | Returns the resolved overlay + the live Settings node key |
| `PUT` | `/umbraco/management/api/v1/aivisibility/settings/` | Validates + persists + publishes; returns the round-tripped record |
| `GET` | `/umbraco/management/api/v1/aivisibility/settings/doctypes` | Lists publish-eligible doctypes for the multi-select source |
| `GET` | `/umbraco/management/api/v1/aivisibility/settings/excluded-pages?skip=0&take=100` | Read-only page list (clamped to take ≤ 200) |

### First-run onboarding hint

On first visit to the AI Visibility Settings dashboard, an info-level notice appears at the top reminding adopters that the package is already producing default output ("AI Visibility is now active and producing default output…"). Click `Dismiss` to hide it for your user account; the notice is **per-user**, keyed by your Backoffice user `unique` GUID, and survives browser refreshes and re-logins.

Storage backing: `localStorage` keyed by `aivisibility.onboarding.dismissed.v1.{userUnique}`. The `v1.` segment lets a future onboarding scheme (a future onboarding scheme tying into AI traffic logs) ship a parallel key without ambiguity over which version dismissed a given user. Adopters running storage-disabled browser modes (incognito with site-data blocking) will see the notice each session — the dismiss handler degrades gracefully (no exception, no broken UI) but the flag does not persist across sessions in that mode.

The notice does **not** auto-hide after the first AI-traffic-dashboard request — that auto-hide is deferred to a future release. Until then, the dismiss button is the only signal.

## Discoverability headers + Razor TagHelpers

From v0.7, every opted-in HTML response carries an automatic HTTP `Link: </path.md>; rel="alternate"; type="text/markdown"` header so AI crawlers can find the Markdown alternate without URL guessing. Two optional Razor TagHelpers (`<llms-link />` and `<llms-hint />`) emit the equivalent in document markup for adopters who want body-side discoverability or visually-hidden hint text. See [`docs/data-attributes.md`](data-attributes.md) for the copy-paste setup.

Installing the package auto-registers the TagHelpers: an MSBuild target shipped inside the `.nupkg` ensures `@addTagHelper Umbraco.Community.AiVisibility.LlmsTxt.*, Umbraco.Community.AiVisibility` is present in `Views/_ViewImports.cshtml`. The directive uses the namespace-scoped form (deliberately narrower than the wildcard `*, Umbraco.Community.AiVisibility` so future internal types don't auto-register as adopter-facing TagHelpers). On a fresh `dotnet new umbraco` project the file gets created with just that directive; on an existing project the directive is appended once and is idempotent thereafter — your existing scoping choice (wildcard, namespace-scoped, or a more-specific subset) is preserved as long as some directive referencing the `Umbraco.Community.AiVisibility` assembly is already in the file. After the first build you may see `Views/_ViewImports.cshtml` show up as modified in `git status`. That's expected, it only happens once, and committing the change is the intended workflow.

If the `<llms-link />` TagHelper doesn't resolve after install, grep `Views/_ViewImports.cshtml` for `Umbraco.Community.AiVisibility` — the idempotency check matches any occurrence of the assembly name (including in Razor comments, `@using` directives for sub-namespaces, or stale references). Remove the stale reference (or add an explicit `@addTagHelper Umbraco.Community.AiVisibility.LlmsTxt.*, Umbraco.Community.AiVisibility` directive) and re-run the build.

To opt out of auto-registration entirely — for adopters with strict CI clean-tree checks, an `Areas/*` layout where the project-root `Views/_ViewImports.cshtml` doesn't apply, or a deliberate non-registration during refactor — set `<AiVisibilityDisableTagHelperAutoImport>true</AiVisibilityDisableTagHelperAutoImport>` in `Directory.Build.props` or the consuming `csproj`. Opting out makes you responsible for manually adding the `@addTagHelper` directive in whichever `_ViewImports.cshtml` files your views actually consume.

Two additional response headers ride the existing Markdown writer:

- **`X-Markdown-Tokens: <integer>`** — character-based estimate of the body's token count, emitted on every 200 Markdown response (omitted on 304 — body-derived).
- **`Content-Signal: <directives>`** — Cloudflare's content-use policy header. Off by default; configurable per-site and per-doctype (see [`docs/data-attributes.md`](data-attributes.md) for `appsettings` shape).

The MCP Server Card / Agent Skills / WebMCP / OAuth / commerce-protocol surfaces that the [`isitagentready.com`](https://isitagentready.com) scanner checks for are intentionally NOT shipped — they're concerns of the application layer (what services the site offers, who the agent is, how transactions clear), not the content-rendering middleware. See [`docs/data-attributes.md` § Out of scope (intentionally)](data-attributes.md#out-of-scope-intentionally) for the full list and rationale.

## Robots audit Health Check

From v0.8, the Backoffice **Settings → Health Check → LLMs** group surfaces a `LLMs robots.txt audit` check that fetches your site's `/robots.txt` and cross-references it against the [`ai-robots-txt/ai.robots.txt`](https://github.com/ai-robots-txt/ai.robots.txt) AI-crawler list. Findings appear grouped by category (training / search-retrieval / user-triggered / opt-out) with copy-pasteable suggested removals.

**The package never modifies your `/robots.txt`** — it audits and surfaces, you decide. See [`docs/robots-audit.md`](robots-audit.md) for the full contract.

| Setting | Default | Effect |
|---|---|---|
| `AiVisibility:RobotsAuditOnStartup` | `true` | Run a one-shot audit at host startup (per scheduling-publisher / single-instance role only — multi-front-end installs don't all hammer their own origin). |
| `AiVisibility:RobotsAuditor:RefreshIntervalHours` | `24` | Recurring refresh cadence via Umbraco's `IDistributedBackgroundJob` (exactly-once across a load-balanced deployment). Set to `0` to disable the recurring refresh; the on-demand Health Check view still works. |
| `AiVisibility:RobotsAuditor:FetchTimeoutSeconds` | `5` | Per-host `/robots.txt` fetch timeout (seconds). Clamped to `[1, 60]` at consumption. |
| `AiVisibility:RobotsAuditor:DevFetchPort` | `null` | **Dev-only escape hatch.** Overrides the scheme default port for the audit fetch (e.g. `44314` for a TestSite on Kestrel). **DO NOT set in production** — production deploys serve `/robots.txt` on 443/80. Live in `appsettings.Development.json` only. |
| `AiVisibility:RobotsAuditor:RefreshIntervalSecondsOverride` | `null` | **Dev-only escape hatch.** Forces seconds-precision refresh cycles instead of `RefreshIntervalHours`. **DO NOT set in production** — would hammer adopter origins. Live in `appsettings.Development.json` only. |

The AI-bot list is **synced from upstream at build time** with SHA pinning — only a list matching the reviewed pin is embedded (protects against silent feed tampering). If upstream has changed, or the build is offline, the committed snapshot at `Umbraco.Community.AiVisibility.Core/Robots/AiBotList.fallback.txt` is embedded instead, with a warning.

Adopters can replace the auditor entirely by registering a Singleton `IRobotsAuditor` of their own (Singleton lifetime is required — see [`docs/robots-audit.md` § Custom auditors](robots-audit.md#custom-auditors)).

## Upgrading to v1.5

v1.5.0 runs on Umbraco 17.3.2+ and Umbraco 18. No configuration change is required.

**Moving a site to Umbraco 18?** Upgrade in this order:

1. Update this package to 1.5.0 while the site is still on Umbraco 17, and start the site once.
2. Upgrade Umbraco to 18.

Version 1.4.0 blocks the Umbraco 18 upgrade, and 1.3.0 and earlier do not run on it.

Check these if your own code touches them, on Umbraco 17 as well as 18:

- **The package's Swagger document is gone.** `/umbraco/swagger/umbracocommunityaivisibility/swagger.json` no longer exists. The Management API endpoints are unchanged.
- **`HostnameRootResolver` takes `ILanguageService`** in its constructor instead of `ILocalizationService`. This only matters if you construct or subclass it.
- **`CreatingRequestNotification` now fires** when the package resolves a `.md` URL or renders a page through Razor. If you handle that notification, check that your handler is happy to run for those requests too.

The full list of changes is in [`CHANGELOG.md`](../CHANGELOG.md).

## Upgrading to v1.4

v1.4.0 is a drop-in upgrade for Umbraco 17.3.2+ sites — no configuration change is required. It changes how hijacked pages are fetched by default, so check them after upgrading:

- **What changed:** pages rendered through the loopback (hijacked or custom-controller pages under `RenderStrategy:Mode` `Auto` or `Loopback`) are now fetched inside the app by default (`RenderStrategy:LoopbackTransport: InMemory`) instead of over HTTP. This fixes `.md` and `/llms-full.txt` on Azure App Service multisite installs and sites behind Application Gateway (#5). Pages that render through normal Razor are not affected. See [Loopback transport — in memory by default](#loopback-transport--in-memory-by-default).
- **What to check:** request the `.md` URL of one or two hijacked pages (one per domain on a multisite install) and check `/llms-full.txt` includes them. Clear `/llms-full.txt` from any CDN cache if it was cached while pages were failing.
- **How to revert:** set `AiVisibility:RenderStrategy:LoopbackTransport` to `Network` and restart the site. That is exactly the v1.3.0 behaviour, including `LoopbackBaseUrl`, which the in-memory transport ignores.
- **Public Access changes** now clear the `/llms.txt` and `/llms-full.txt` caches straight away, and hreflang variants excluded for their culture are no longer listed in `/llms.txt`.
- **Umbraco 17 only:** v1.4.0 declares `[17.3.2, 18.0.0)`. Umbraco 18 is supported from [v1.5](#upgrading-to-v15).

The full list of changes is in [`CHANGELOG.md`](../CHANGELOG.md).

## Upgrading to v1.3

v1.3.0 is a drop-in upgrade for the v17 package — no configuration change is required, and adopters who change no configuration see no change beyond the fixes. Five things to know:

- **`SkipSettingsDoctype` now skips only the settings doctype.** If you run with `AiVisibility:Migrations:SkipSettingsDoctype: true`, the package migration now runs on upgrade: it creates the `aiVisibilityRequestLog` table that backs the AI Traffic dashboard (previously never created with the flag on) and records the doctype step as skipped. Turning the flag off later will not create the doctype or composition — create or import them yourself. See [uSync coexistence](#usync-coexistence).
- **The exclusion checkbox moves into an "AI Visibility" tab** on the first boot after upgrading, but only if the **AI Visibility Exclusion (composition)** is unedited. Doctypes with no tabs of their own then show their existing properties under a "Generic" tab. uSync users see the moved composition as a difference — export and commit it from one environment. `SkipSettingsDoctype: true` skips the move. See [Where the checkbox appears in the editor](#where-the-checkbox-appears-in-the-editor).
- **Member-protected pages and custom `IExclusionEvaluator`s now govern `/llms.txt` and `/llms-full.txt`.** Pages behind Umbraco Public Access, and pages a custom evaluator excludes, no longer appear in either manifest (they were already excluded from the `.md` route). The manifests now call your evaluator when they rebuild, so a custom evaluator that throws makes `/llms.txt` or `/llms-full.txt` return `500` on that rebuild (before 1.3 the manifests never called it).
- **ReverseMarkdown 6.3.0 and AngleSharp 1.5.2.** Custom extractors that use ReverseMarkdown or AngleSharp now compile against these versions (see [`dependency-status.md`](dependency-status.md)). The upgrade fixes empty headings; other small Markdown output differences you may see: `&amp;` in text now renders as `&`, and some blank-line and non-breaking-space spacing differs.
- **Hard-refresh the backoffice once after upgrading.** A browser that had the backoffice open on 1.2.1 may have cached the old bundle entry, which imports a file that no longer ships; one hard refresh (Ctrl/Cmd + Shift + R) loads the new bundle.

The full list of changes is in [`CHANGELOG.md`](../CHANGELOG.md).

## Upgrading from v0.7 to v0.8

The robots audit ships as net-new surface — existing routes, headers, and DI shapes are unchanged. Notable new artefacts:

- New `Umbraco.Community.AiVisibility/Robots/` and `Umbraco.Community.AiVisibility/Telemetry/` namespaces.
- New build-time MSBuild target `SyncAiBotList` — embeds an AI-bot list resource into the assembly. Online + offline build paths both work.
- New `IRobotsAuditor` extension point. Adopters wanting custom audit semantics override via `services.AddSingleton<IRobotsAuditor, MyImpl>()`.
- New `AiVisibility:RobotsAuditOnStartup` + `AiVisibility:RobotsAuditor:*` configuration keys.

## Upgrading from v0.6 to v0.7

v0.7 introduced breaking changes for adopters who customise the Markdown response pipeline. The full set of changes is in [`CHANGELOG.md`](../CHANGELOG.md); the load-bearing items:

- **`MarkdownController` constructor signature changed.** Two new dependencies (`IExclusionEvaluator`, `IOptionsMonitor<AiVisibilitySettings>`) and the private `IsExcludedAsync`/`TryReadExcludeBool` helpers were removed in favour of the shared `IExclusionEvaluator` seam. Adopters who subclass or service-locate `MarkdownController` directly will fail to compile until they update; the controller is intended as the package's own surface, not an extension seam, so the breaking change is loud-by-design.
- **`IMarkdownResponseWriter.WriteAsync` gained a 4th parameter `string? contentSignal`.** A 3-arg overload remains available as `[Obsolete]` (it forwards to the 4-arg version with `contentSignal: null`) so adopters who *call* the interface keep working with a deprecation warning. Adopters who *implement* the interface must add the 4-arg overload and will lose Content-Signal emission until they wire it through.
- **New `Link: rel="alternate"` HTTP header on every opted-in HTML response.** Add `AiVisibility:DiscoverabilityHeader:Enabled: false` to suppress globally. See [`data-attributes.md`](data-attributes.md#http-link-discoverability-header) for the full gating contract.
- **New `<llms-link />` and `<llms-hint />` Razor TagHelpers.** Opt-in via `_ViewImports.cshtml` — see [`data-attributes.md`](data-attributes.md#razor-taghelpers--llms-link--and-llms-hint-).
- **New `Content-Signal` configurable Markdown response header.** Off by default; configure under `AiVisibility:ContentSignal:*`.
- **New `IExclusionEvaluator` public seam.** The default `DefaultExclusionEvaluator` is `public sealed` — adopters can wrap-and-delegate via the DI Decorator pattern. See [`data-attributes.md` § Customising the exclusion contract](data-attributes.md#customising-the-exclusion-contract).
- **New RCL static asset at `/umbraco-community-aivisibility.css`.** Optional; needed only if you use `<llms-hint />` and don't already ship a `.visually-hidden` (or equivalent) class.

Single-route adopters (only consuming `/llms.txt`, `/llms-full.txt`, or `.md` URLs without subclassing or implementing the package interfaces) need no code changes.

## Notifications + request log + UA classification

From v0.9, every successful Markdown / `/llms.txt` / `/llms-full.txt` response publishes a sealed Umbraco notification (fire-and-forget) and the package's default writer persists a non-PII row to `aiVisibilityRequestLog` in your host DB. **Subscribe in your composer to consume the events; override `IRequestLog` to redirect to App Insights / Serilog / a custom sink.** See [`docs/extension-points.md`](extension-points.md) for the full contract.

### Configuration keys reference

| Key | Default | Effect |
|---|---|---|
| `AiVisibility:RequestLog:Enabled` | `true` | Kill switch for the package's default writer. When `false`, notifications STILL fire (they're public events decoupled from the writer) — only the default DB write short-circuits. |
| `AiVisibility:RequestLog:QueueCapacity` | `1024` | Bounded channel capacity. Clamped at runtime to `[64, 65536]`. `DropOldest` semantics shed oldest entries on overflow. |
| `AiVisibility:RequestLog:BatchSize` | `50` | Drainer batch size. Clamped to `[1, 1000]`. |
| `AiVisibility:RequestLog:MaxBatchIntervalSeconds` | `1` | Maximum interval between batch flushes when the queue isn't yet full. Clamped to `[1, 60]`. |
| `AiVisibility:RequestLog:OverflowLogIntervalSeconds` | `60` | How often the writer logs an overflow Warning under sustained crawl. Clamped to `[5, 3600]`. |
| `AiVisibility:LogRetention:DurationDays` | `90` | Days to retain rows in `aiVisibilityRequestLog`. Set to `0` (or any value `≤ 0`) to disable retention — rows persist indefinitely. Otherwise clamped to `[1, 3650]` (10 years). The disable check happens BEFORE clamping. |
| `AiVisibility:LogRetention:RunIntervalHours` | `24` | Retention job cadence. Set to `0` (or any value `≤ 0`) to disable the recurring DELETE — `Period` returns `Timeout.InfiniteTimeSpan`. Otherwise clamped to `[1, 8760]`. The disable check happens BEFORE clamping. |
| `AiVisibility:LogRetention:RunIntervalSecondsOverride` | `null` | Dev-only escape hatch — seconds-precision cycles for an internal two-instance test gate. **Do not set in production.** Clamped to `[1, 86400]`. |

### PII discipline

The notification payloads + the `aiVisibilityRequestLog` columns capture **path, content key, culture, UA classification, known crawler name, referrer host** ONLY. Never query strings, cookies, tokens, session IDs, or full referrer paths. Adopter handlers MUST honour the same discipline if they forward data to external sinks.

## Upgrading from v0.8 to v0.9

v0.9 introduced breaking changes for adopters who construct `MarkdownController`, `LlmsTxtController`, `LlmsFullTxtController`, or `AcceptHeaderNegotiationMiddleware` directly. Each gained one new constructor parameter (`ILlmsNotificationPublisher`); the controllers are intended as the package's own surfaces, so the breaking change is loud-by-design. Adopters who consume the routes via HTTP only — or who subscribe via `INotificationAsyncHandler<T>` — need no code changes.

## AI Traffic Backoffice dashboard

From v0.10, the Backoffice **Settings** section adds a second tile: **AI Traffic**. The dashboard is a read-only mini-analytics surface backed by the `aiVisibilityRequestLog` table populated by the request log writer.

- **Default range** is the last 7 UTC days. Use the date-range pickers (top of the dashboard) to widen up to 365 days; wider ranges clamp server-side and surface the `X-AiVisibility-Range-Clamped: true` response header (the dashboard updates the `From` field to the effective post-clamp value).
- **Classification chips** — one per UA class with at least one row in the current range, sorted by descending count. Click to filter (multi-select); click again to deselect; deselect all to see every class. Chip colours: AI classes (training / search / user-triggered) render primary; deprecated AI tokens render warning; human browsers render positive; non-AI crawlers + unknown render neutral.
- **Pagination** — `<uui-pagination>` appears when results span more than one page (default page size 50; clamped at 200 per request via `AiVisibility:Analytics:MaxPageSize`). Ordering is `createdUtc DESC, id DESC` for stable round-trips across page changes.
- **Soft cap** — when total in-range rows exceed `AiVisibility:Analytics:MaxResultRows` (default 10000), the dashboard surfaces a "Showing first N results" footer prompting you to narrow the range or filter by class.
- **Empty state** — when zero rows match the current filter, the dashboard surfaces "No AI traffic recorded yet for this filter. The package is logging — check back later." plus an additional retention-aware hint when the range is older than `AiVisibility:LogRetention:DurationDays`.
- **Permissions** — the dashboard mounts under `Umb.Section.Settings`. Editors without Settings-section access do not see the tile; direct API calls return HTTP 403.

The dashboard reads via six `Management API` operations under `/umbraco/management/api/v1/aivisibility/analytics/`: `requests` (paginated rows), `classifications` (chip source), `summary` (header total + first/last seen), `top-pages` (hits per page; optional `bot` and `take`), `bots` (hits per known crawler or AI tool; optional `take`), `retention` (one-shot `DurationDays` lookup). All require bearer-token auth via the standard `UMB_AUTH_CONTEXT.getOpenApiConfiguration()` pattern.

### Configuration keys reference

| Key | Default | Notes |
|---|---|---|
| `AiVisibility:Analytics:DefaultPageSize` | `50` | Default page size when the request omits `?pageSize=`. Clamped at runtime to `[1, MaxPageSize]`. |
| `AiVisibility:Analytics:MaxPageSize` | `200` | Maximum allowed page size; requests above this clamp DOWN. Defends against unbounded JSON response sizes. |
| `AiVisibility:Analytics:DefaultRangeDays` | `7` | Default range span when the request omits `?from=`. |
| `AiVisibility:Analytics:MaxRangeDays` | `365` | Maximum allowed range span. Wider requests clamp `from = to - MaxRangeDays.Days` AND surface the `X-AiVisibility-Range-Clamped: true` response header. |
| `AiVisibility:Analytics:MaxResultRows` | `10000` | Soft cap on total in-range matching rows. When exceeded, the response body carries `totalCappedAt`; the dashboard shows the "Showing first N results — narrow your date range" footer. Set to `0` (or any value `≤ 0`) to disable the cap surface entirely. |

### Read-side caveat (adopter `IRequestLog` overrides)

The dashboard reads DIRECTLY from the host DB's `aiVisibilityRequestLog` table via NPoco. Adopters who replace the default `IRequestLog` with a non-DB sink (App Insights, Serilog, custom queue) will see an **empty dashboard** — the table is the empty-by-design state when no writes land in it. v1 does not ship a pluggable read seam; ship your own dashboard against your own analytics sink. See [`docs/extension-points.md`](extension-points.md) for the full discussion.

## Upgrading from v0.9 to v0.10

v0.10 is non-breaking. The new dashboard manifest is additive — the existing "AI Visibility" Settings tile is unaffected. Adopters upgrading from v0.9 see the new "AI Traffic" tile appear under Settings as soon as they upgrade.

## What's not in this release yet

On the roadmap:

- Full headless rendering (Delivery API + external frontend), planned for a later release — see [`headless.md`](headless.md) for what works today and the current workaround.
- `/llms-full.txt` pagination + cross-instance cache pre-warm for very large sites.

## Anti-patterns the package will NOT ship

These are common asks that the package explicitly refuses:

- User-Agent sniffing for Markdown delivery (cloaking; Google penalty)
- `<meta name="llms">` injection (rejected by WHATWG)
- `/.well-known/ai.txt` (no spec, no consensus)
- AI/human toggle UI button (decorative; AI doesn't click)
- `rel="canonical"` from `.md` back to HTML
- Property-walking content registry (architectural principle: the Umbraco template is the canonical visual form of content)
