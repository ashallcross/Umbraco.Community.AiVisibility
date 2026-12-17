# Extension points

This page is the canonical adopter reference for the package's three public notifications, two new extension-point interfaces, and the seams shipped in earlier releases — the canonical reference for **subscribing to events**, **overriding the default writer**, and **overriding UA classification**.

> **PII discipline.** Notifications and the request-log table capture **path, content key, culture, UA classification, known crawler name, referrer host** ONLY. The crawler name is a token from the package's own lists (for example `GPTBot`), never the raw User-Agent string. Never query strings, cookies, tokens, session IDs, or full referrer paths. Adopter handlers MUST honour the same discipline if they forward data to external sinks.

---

## Notifications

The package publishes one notification per successful (200) response across the three routes:

| Notification | Fires from | Payload |
|---|---|---|
| `MarkdownPageRequestedNotification` | `MarkdownController.Render` (`.md` route) + `AcceptHeaderNegotiationMiddleware` (Accept-negotiated path) | `Path`, `ContentKey`, `Culture`, `UserAgentClassification`, `ReferrerHost`, `BotName` |
| `LlmsTxtRequestedNotification` | `LlmsTxtController.Render` | `Hostname`, `Culture`, `UserAgentClassification`, `ReferrerHost`, `BotName` |
| `LlmsFullTxtRequestedNotification` | `LlmsFullTxtController.Render` | `Hostname`, `Culture`, `UserAgentClassification`, `ReferrerHost`, `BytesServed`, `BotName` |

All three classes are sealed POCO records (get-only properties, all-args ctor). All three implement `Umbraco.Cms.Core.Notifications.INotification` and are dispatched via Umbraco's `IEventAggregator` in fire-and-forget mode (`PublishAsync`). **Skipped on 304 / 404 / 500.**

### Subscribing — `INotificationAsyncHandler<T>` (recommended)

```csharp
using Umbraco.Community.AiVisibility.Notifications;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;

public sealed class AnalyticsComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder) =>
        builder.AddNotificationAsyncHandler<MarkdownPageRequestedNotification, MarkdownAnalyticsHandler>();
}

public sealed class MarkdownAnalyticsHandler : INotificationAsyncHandler<MarkdownPageRequestedNotification>
{
    private readonly ILogger<MarkdownAnalyticsHandler> _log;
    public MarkdownAnalyticsHandler(ILogger<MarkdownAnalyticsHandler> log) => _log = log;

    public Task HandleAsync(MarkdownPageRequestedNotification n, CancellationToken ct)
    {
        _log.LogInformation(
            "AI traffic: {Path} {Class} {ContentKey}",
            n.Path,
            n.UserAgentClassification,
            n.ContentKey);
        return Task.CompletedTask;
    }
}
```

### Subscribing — sync `INotificationHandler<T>`

Same pattern via `builder.AddNotificationHandler<TNotification, THandler>()`. Sync handlers are dispatched on the request thread; **keep them fast** or queue work to your own background channel.

### Adopter-handler exception isolation

Adopter handler exceptions are caught at Umbraco's dispatcher layer and logged at `Warning`. **They never break our routes.** The package's own default handler (`DefaultRequestLogHandler`) adopts the same try/catch defence-in-depth around `IRequestLog.EnqueueAsync` so a custom writer fault can't degrade publication for sibling handlers.

---

## `IRequestLog` — request-log writer

The package's default writer (`DefaultRequestLog`) enqueues entries into a process-wide bounded `Channel<T>` and a background drainer batch-writes to the host DB's `aiVisibilityRequestLog` table. Adopters override the interface to redirect logging to App Insights, Serilog, a custom table, or a no-op.

### Lifetime contract — Singleton only

```csharp
// ✅ ACCEPTED — Singleton override wins; the package's TryAddSingleton no-ops
services.AddSingleton<IRequestLog, MyAppInsightsLog>();

// ❌ REJECTED at composer-time — InvalidOperationException
services.AddScoped<IRequestLog, MyScopedLog>();
services.AddTransient<IRequestLog, MyTransientLog>();
```

`NotificationsComposer.Compose` throws `InvalidOperationException` if a non-Singleton lifetime is registered ([`architecture.md` § Lifetime + thread-safety constraints](architecture.md#lifetime--thread-safety-constraints)).

> **Register before `NotificationsComposer` runs.** The composer-time hard-validation only inspects registrations present when the composer executes. If your `IComposer` runs AFTER `NotificationsComposer` (via `[ComposeAfter(typeof(NotificationsComposer))]`, alphabetical ordering by type name, or a `services.AddScoped<IRequestLog, ...>` after `IUmbracoBuilder.Build()`) the validation is bypassed at composer-time. Microsoft DI's runtime `ValidateScopes` would still catch a captive Scoped → Singleton mismatch at boot — but the soonest, clearest error message comes from registering before `NotificationsComposer`.

Adopters needing a Scoped impl wrap it in a Singleton facade:

```csharp
public sealed class ScopedLogFacade : IRequestLog
{
    private readonly IServiceScopeFactory _scopeFactory;
    public ScopedLogFacade(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public async Task EnqueueAsync(RequestLogEntry entry, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var inner = scope.ServiceProvider.GetRequiredService<MyScopedLog>();
        await inner.EnqueueAsync(entry, ct);
    }
}
```

### Best-effort logging by design

The default writer's bounded channel uses `BoundedChannelFullMode.DropOldest` — under sustained crawl load, oldest entries are shed so the most recent traffic is preserved. The drainer runs **only on the scheduling instance** (`IServerRoleAccessor.CurrentServerRole ∈ { SchedulingPublisher, Single }`) — multi-instance front-end servers each hold their own per-process channel and drop entries on overflow. **Adopters needing durable cross-instance analytics override `IRequestLog`** with a sink that writes synchronously / per-instance.

### Examples

**No-op (kill-switch)** — equivalent to `AiVisibility:RequestLog:Enabled: false`:

```csharp
public sealed class NoOpRequestLog : IRequestLog
{
    public Task EnqueueAsync(RequestLogEntry entry, CancellationToken ct) => Task.CompletedTask;
}

services.AddSingleton<IRequestLog, NoOpRequestLog>();
```

**App Insights forwarder**:

```csharp
public sealed class AppInsightsRequestLog : IRequestLog
{
    private readonly TelemetryClient _telemetry;
    public AppInsightsRequestLog(TelemetryClient telemetry) => _telemetry = telemetry;

    public Task EnqueueAsync(RequestLogEntry entry, CancellationToken ct)
    {
        _telemetry.TrackEvent("AiVisibilityRequest", new Dictionary<string, string>
        {
            ["Path"] = entry.Path,
            ["UserAgentClass"] = entry.UserAgentClass,
            ["Culture"] = entry.Culture ?? "",
            ["ReferrerHost"] = entry.ReferrerHost ?? "",
            ["ContentKey"] = entry.ContentKey?.ToString() ?? "",
        });
        return Task.CompletedTask;
    }
}

services.AddSingleton<IRequestLog, AppInsightsRequestLog>();
```

---

## `IUserAgentClassifier` — UA classification

The default classifier (`DefaultUserAgentClassifier`) projects `AiBotList` into a token-to-class map, returning one of the seven `UserAgentClass` values: `AiTraining`, `AiSearchRetrieval`, `AiUserTriggered`, `AiDeprecated`, `HumanBrowser`, `CrawlerOther`, `Unknown`.

### `BotCategory` → `UserAgentClass` mapping

| `AiBotEntry` source | `UserAgentClass` |
|---|---|
| `IsDeprecated == true` (any category) | `AiDeprecated` |
| `BotCategory.Training` | `AiTraining` |
| `BotCategory.SearchRetrieval` | `AiSearchRetrieval` |
| `BotCategory.UserTriggered` | `AiUserTriggered` |
| `BotCategory.OptOut` (e.g. `Google-Extended`) | `AiTraining` |
| `BotCategory.Unknown` | `AiTraining` (conservative — still in the AI-bot list) |
| (no AI match) → `Googlebot`/`bingbot`/etc. | `CrawlerOther` |
| (no AI / crawler match) → `Mozilla`/`AppleWebKit`/etc. | `HumanBrowser` |
| (no match anywhere; null/empty) | `Unknown` |

Match priority: **AI tokens first (longest substring), then non-AI crawlers, then browser tells.**

### Adopter override

```csharp
public sealed class CustomClassifier : IUserAgentClassifier
{
    public UserAgentClass Classify(string? userAgent) =>
        string.IsNullOrEmpty(userAgent) ? UserAgentClass.Unknown
        : userAgent.Contains("MyCustomBot", StringComparison.OrdinalIgnoreCase) ? UserAgentClass.AiTraining
        : UserAgentClass.Unknown;
}

services.AddSingleton<IUserAgentClassifier, CustomClassifier>();
```

### Naming the crawler

A classifier can also implement `IBotNameProvider`. Its `IdentifyBot(userAgent)` returns the name stored in the `botName` column and shown in the AI Traffic dashboard. The default classifier implements it and returns the matched token, for example `GPTBot`, `ClaudeBot` or `Googlebot`, and `null` for browsers and unknown clients.

The interface is optional: a custom classifier without it keeps working and logs no name. To log one, implement it on your classifier and return a fixed token. **Never return the raw User-Agent string**: the value is stored in the database.

> The `IUserAgentClassifier` Singleton requirement is **not** composer-time enforced (unlike `IRequestLog`). The DI gate's `ValidateScopes = true` catches captive-dep misuse at boot.

---

## Other surfaces (no public extension)

- **`LogRetentionJob` (`IDistributedBackgroundJob`)** — sealed; not an extension point. Adjust cadence via `AiVisibility:LogRetention:DurationDays` + `RunIntervalHours`. Set `DurationDays: 0` to disable retention entirely.
- **`RequestLogDrainHostedService` (`IHostedService`)** — internal to the default `DefaultRequestLog` shape; bypassed when an adopter overrides `IRequestLog`.
- **`IPageRendererStrategy`** — the render seam `PageRenderer` dispatches to, keyed by `RenderStrategyMode`. The interface and its `PageRenderResult` outcome type are **internal**, so an adopter cannot implement a custom strategy; the seam is not a public extension point and its shape is free to change between releases. What *is* adopter-facing is **selecting** among the three shipped strategies via `AiVisibility:RenderStrategy:Mode` (`Auto` | `Razor` | `Loopback`) — see [`configuration.md`](configuration.md#aivisibilityrenderstrategy--page-rendering-for-hijacked-content). Note that the runtime error text raised when a keyed strategy is missing suggests registering a custom strategy; that path is available to package-internal code only.

---

## Backoffice consumers of `IRequestLog`

The AI Traffic Backoffice dashboard (under `Settings`) reads recent request rows DIRECTLY from the host DB's `aiVisibilityRequestLog` table via NPoco — it does **NOT** go through `IRequestLog`. The interface is write-only by design (`EnqueueAsync` is its only method).

**Implications when you replace `IRequestLog`:**

- The dashboard will appear **empty** for adopters who redirect `EnqueueAsync` to App Insights / Serilog / custom queues — no rows ever land in `aiVisibilityRequestLog`, so there's nothing for the read path to surface.
- This is by design for v1. A pluggable read seam (`IAnalyticsReader`) is **deferred, with no planned version**, pending real-adopter demand. Adopters who need analytics over their own sink ship their own dashboard against their own data.
- The `IAnalyticsReader` interface DOES exist in the package surface (testability seam), but is not advertised as an adopter extension point and the default implementation is internal — substitutions are unsupported in v1.

If the empty-dashboard state is unacceptable, the v1 path is: keep the default `IRequestLog` writer (the package's host-DB bounded-channel drainer) AND additionally subscribe your own `INotificationAsyncHandler<T>` to forward to App Insights / Serilog / etc. The notifications fire regardless of the writer override; both can coexist.

---

## Other extension points (cross-references)

- **`IRobotsAuditor`** — runs the build-time AI-bot list against the host site's `robots.txt` and surfaces blocking advice via the Backoffice Health Check view. See [`robots-audit.md`](robots-audit.md). Lifetime: Singleton (composer-time hard-validation enforced by `RobotsComposer`).
- **`IExclusionEvaluator`** — the single per-page exclusion decision (per-page `excludeFromLlmExports` bool plus any `AiVisibility:ExclusionPropertyAliases`, per-doctype list) used by `MarkdownController`, `AcceptHeaderNegotiationMiddleware`, the discoverability `Link` header, the Razor TagHelpers, both `/llms.txt` and `/llms-full.txt` manifests (evaluated per page on a manifest cache miss), and the Settings dashboard's excluded-pages Management API (called with the backoffice request host and `culture: null`, so a page excluded in only one culture by a culture-variant configured property may not be listed there). The default evaluator also consults `IPublicAccessService.IsProtected(...)` so member-protected content is excluded from every Markdown surface and both manifests. Lifetime: Scoped. See [`data-attributes.md` § Customising the exclusion contract](data-attributes.md#customising-the-exclusion-contract).
- **`ISettingsResolver`** — overlays the appsettings + Settings-doctype configuration into a `ResolvedLlmsSettings` per-request. See [`getting-started.md` § Settings doctype](getting-started.md#settings-doctype--backoffice). Adopter overrides go via `services.AddScoped<ISettingsResolver, MyResolver>()`; resolver throws degrade gracefully to appsettings-only.
- **`IMarkdownContentExtractor`** + **`IContentRegionSelector`** — the seam between `IPublishedContent` and the Markdown body. Adopters who need a different HTML→Markdown pipeline (e.g. inject custom Markdig pipelines, transform images, etc.) override these. See [`getting-started.md` § Customising extraction](getting-started.md#customising-extraction). The package's `Caching/` decorator wraps any registration; bypass-extractor adopters get a one-shot `Information` log line at boot.
- **`ILlmsTxtBuilder`** + **`ILlmsFullBuilder`** — the per-route manifest builders for `/llms.txt` and `/llms-full.txt`. Pure functions over `(host, culture, root content, pages, settings)` — no HTTP / scope dependencies. See `Umbraco.Community.AiVisibility.Core/LlmsTxt/` for the public contracts; default behaviour is the canonical `llms.txt` shape from llmstxt.org.
