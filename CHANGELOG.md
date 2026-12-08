# Changelog

All notable changes to **Umbraco.Community.AiVisibility** are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the package follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html) (with a pre-1.0 caveat: v0.x minor versions may include breaking changes — call-outs below).

## [v1.5.0] — 2026-12-08: Umbraco 18 support

Minor release of `Umbraco.Community.AiVisibility`. One package now runs on Umbraco 17 (17.3.2 or later) and Umbraco 18. **Moving a site to Umbraco 18? Update this package first**; see the [upgrade note](#migration-from-v140). The public contracts — `/llms.txt`, `/llms-full.txt`, `*.md`, `Accept: text/markdown`, the `Link: rel="alternate"` header, `data-llms-*` attributes and `<link rel="alternate">` markup — are unchanged.

### Breaking changes

These affect custom code only, on Umbraco 17 as well as 18.

- **The package's Swagger document is removed**, because Umbraco 17 and 18 share no API for it. `/umbraco/swagger/umbracocommunityaivisibility/swagger.json` no longer exists, and neither do the public `BackofficeApiComposer` class and the types nested in it. The Management API endpoints are unchanged.
- **The `HostnameRootResolver` constructor** takes `ILanguageService` instead of `ILocalizationService`, which Umbraco 18 removed. `IHostnameRootResolver` is unchanged.

### Added

- **Umbraco 18 support.** The dependency range is now `[17.3.2, 19.0.0)`.

- **`AiVisibility:RobotsAuditor:Hosts`** lets you name the hosts the robots.txt audit checks instead of relying on discovery. Discovery (unchanged, still the default) audits every Umbraco domain binding and, in the Health Check view, the host of the current backoffice request, so a backoffice on a different host from the public site, or a site behind a CDN, could be audited at the wrong address. When `Hosts` is set (host names or `http(s)` URLs), exactly those hosts are audited by the Health Check view, the recurring refresh job and the startup audit. See [`docs/configuration.md`](docs/configuration.md). Thanks to Jeavon (#10).
- **Opt-in `AiVisibility:PreserveJsonLd`** keeps JSON-LD structured data in the per-page Markdown. When `true`, every `<script type="application/ld+json">` in the rendered page (including `<head>`) is appended to the `*.md` / `Accept: text/markdown` response as a single fenced `json` block at the end of the document, one script per line; scripts inside `data-llms-ignore` are skipped. A page's JSON-LD is part of its `ETag`, so clients holding a copy from before the setting changed get the new body rather than a `304`. Default `false` — nothing changes unless you turn it on, and `/llms.txt` and `/llms-full.txt` never include it. `MarkdownExtractionResult.Found` gains an overload with a `jsonLd` parameter; the existing signature is unchanged. appsettings only. See [`docs/configuration.md`](docs/configuration.md). Thanks to Jeavon (#9).

### Changed

- **`CreatingRequestNotification` now fires** when the package resolves a `.md` URL or renders a page through Razor. If you handle that notification, your handler now runs for those requests too, and can change the URL they resolve to.

### Migration from v1.4.0

No configuration change required.

- **Staying on Umbraco 17:** update the package. Read the breaking changes above if you have custom code against it.
- **Moving to Umbraco 18:** update the package to 1.5.0 while still on Umbraco 17 and start the site once, then upgrade Umbraco. Version 1.4.0 blocks the Umbraco 18 upgrade.

## [v1.4.0] — 2026-11-30: In-memory loopback rendering; Umbraco 17 only

Minor release of the **v17 package only** (`Umbraco.Community.AiVisibility`). Hijacked pages are now rendered to Markdown inside the app instead of over the network, which fixes `.md` and `/llms-full.txt` on Azure App Service multisite installs and sites behind Application Gateway. This changes how hijacked pages are fetched by default, so read the [upgrade note](#migration-from-v130) before upgrading. The public contracts — `/llms.txt`, `/llms-full.txt`, `*.md`, `Accept: text/markdown`, the `Link: rel="alternate"` header, `data-llms-*` attributes and `<link rel="alternate">` markup — are unchanged.

Fixes #5.

### Fixed

- **Hijacked pages on Azure App Service render to Markdown** (#5). On App Service (Windows, in-process hosting) with custom domains, and on sites behind Application Gateway where the app has only its `*.azurewebsites.net` binding, the loopback render of a hijacked page failed with a TLS error: `.md` returned `500 Markdown extraction failed` and `/llms-full.txt` left the page out. `LoopbackBaseUrl` rescued one domain at most. The loopback render now runs in memory by default (see Added), so no socket, certificate or proxy is involved and every domain renders with no configuration. Thanks to Alfonso for the in-memory transport (#8).
- **Public Access changes show in the manifests straight away.** Adding, changing or removing a Public Access rule now clears the `/llms.txt` and `/llms-full.txt` caches, with no publish needed. The next request to that server reflects the change; on load-balanced setups the other servers pick it up within seconds as they process Umbraco's cache instructions. Before, a protected page could stay listed (or a newly public page stay missing) for up to the manifest cache lifetime.
- **Hreflang variants excluded for their culture are no longer advertised.** With `AiVisibility:Hreflang:Enabled: true`, a sibling-culture variant link is left out of `/llms.txt` when the page is excluded for that culture (for example by a culture-variant `ExclusionPropertyAliases` property), so the manifest no longer lists a `.md` link that returns 404.

### Added

- **`AiVisibility:RenderStrategy:LoopbackTransport`** — `InMemory` (default) or `Network`. `InMemory` runs the loopback request through the site's own ASP.NET Core pipeline inside the process: TLS certificates, firewalls, App Service access restrictions, reverse proxies, Application Gateways and WAFs play no part, and the `Host` header still comes from the page's published URL, so each domain of a multisite install renders its own content. It also works for sites hosted under a path base. `Network` is the v1.3.0 behaviour: a real HTTP request to the site's own binding. Read once, the first time a page is rendered through the loopback; restart the site after changing it. See [`docs/configuration.md`](docs/configuration.md#aivisibilityrenderstrategy--page-rendering-for-hijacked-content).
- With `LoopbackTransport: Network`, a TLS, connection or DNS failure now logs a warning that names the `LoopbackTransport` setting, so the log points at the fix.

### Changed

- **`LoopbackBaseUrl` applies to `LoopbackTransport: Network` only.** The default in-memory transport ignores it. If you set it to work around #5, you can remove it.
- **The loopback render no longer depends on your proxy setup** on the default transport: it routes by the page's published URL and copies the visitor's scheme and path base. `UseForwardedHeaders` is still recommended behind a proxy for the per-host manifest cache; see the reverse-proxy section of [`docs/getting-started.md`](docs/getting-started.md#reverse-proxy--load-balancer).
- **Umbraco dependency range is now `[17.3.2, 18.0.0)`.** The package installs on any Umbraco 17.3.2 or later 17.x site and is compiled against 17.3.2. The new `< 18.0.0` cap stops a v18 site installing a build that cannot run there: Umbraco 18 removed APIs the package uses. Support for Umbraco 18 is planned for 1.5.0. Packages 1.3.0 and earlier declare no upper bound but support Umbraco 17 only; do not install them on Umbraco 18.
- The transitive NuGet advisories that come through the Umbraco 17.3.2 dependency graph are suppressed in this package's own build only. Your site's transitive packages are decided by its own Umbraco version; Umbraco 17.8.2 or later clears them. See [`docs/dependency-status.md`](docs/dependency-status.md).

### Documentation

- [`docs/getting-started.md`](docs/getting-started.md) has a new "Upgrading to v1.4" section, a "Loopback transport" section, and an updated reverse-proxy section.
- [`docs/configuration.md`](docs/configuration.md) documents `LoopbackTransport`; [`docs/architecture.md`](docs/architecture.md) and [`docs/multi-site.md`](docs/multi-site.md) describe the in-memory loopback.
- [`docs/configuration.md`](docs/configuration.md) notes that a culture-variant exclusion property is read for the request culture.
- [`docs/dependency-status.md`](docs/dependency-status.md) covers the new dependency range and the suppressed advisories.
- Full headless support moves to a later release (it was planned for v1.4); see [`docs/headless.md`](docs/headless.md).

### Migration from v1.3.0

Drop-in upgrade for Umbraco 17.3.2+ sites — no configuration change required. Things to know:

- **What changed:** hijacked pages (pages whose controller returns a custom view model, rendered with `RenderStrategy:Mode` `Auto` or `Loopback`) are now fetched inside the app by default instead of over HTTP. Pages that render through normal Razor are not affected.
- **What to check:** after upgrading, request the `.md` URL of one or two hijacked or custom-controller pages, and check `/llms-full.txt` includes them. On a multisite install, check one page per domain. Clear `/llms-full.txt` from any CDN cache if it was cached while pages were failing.
- **How to revert:** set `AiVisibility:RenderStrategy:LoopbackTransport` to `Network` and **restart the site** — this is exactly the v1.3.0 behaviour, including `LoopbackBaseUrl`. If you revert, please open an issue describing what the in-memory render got wrong.
- **Code of your own that renders pages outside a request** (for example a background job) gets a plain `http` inner request with the in-memory transport; on a site that redirects to HTTPS, use `Network` for that case.
- **Umbraco 18:** not supported by this release; NuGet refuses or warns on the install. Stay on Umbraco 17 until 1.5.0.

## [v1.3.0] — 2026-11-12: Community fixes; v13 package end of support

Minor release of the **v17 package only** (`Umbraco.Community.AiVisibility`). Four bug fixes and one new configuration key, all reported by adopters on Umbraco 17.7.x, plus a related exclusion fix for the manifests. Adopters who change no configuration see no change beyond the fixes. The public contracts — `/llms.txt`, `/llms-full.txt`, `*.md`, `Accept: text/markdown`, the `Link: rel="alternate"` header, `data-llms-*` attributes and `<link rel="alternate">` markup — are unchanged.

Fixes #2 #3 #4 #6 #7.

### v13 package: end of support

**`Umbraco.Community.AiVisibility.V13` gets no further releases.** It stays at its last published 1.2.x version, does not receive the fixes below or any later change (including bot-list refreshes), and is **unsupported from December 2026**, when Umbraco 13 reaches end of support. Sites on Umbraco 13 keep working on 1.2.x; move to Umbraco 17+ and this package to pick up fixes. See [`docs/v13-support.md`](docs/v13-support.md).

### Added

- **Configurable exclusion property aliases** (#2). List extra boolean property aliases under `AiVisibility:ExclusionPropertyAliases` (for example `["hidePage"]`) to reuse an existing site-wide "hide page" toggle. A page is excluded when any listed property — or `excludeFromLlmExports`, which is always honoured — is boolean `true` (text values such as `"1"` do not count). Exclusion applies on every surface: `.md` returns 404, no `Link` header, no `Accept` negotiation, no TagHelper output, and the page is left out of `/llms.txt`, `/llms-full.txt` and the Settings dashboard's excluded-pages list. appsettings only — not editable in the backoffice. Nothing configured means behaviour identical to v1.2.1. See [`docs/configuration.md`](docs/configuration.md).

### Fixed

- **Empty Markdown headings** (#6). A heading whose text sits on its own line in the template HTML (`<h2>\n    About us\n</h2>`) now converts to `## About us` instead of an empty `##` followed by an indented code block. Fixed by upgrading ReverseMarkdown 5.3.0 → 6.3.0; the HTML → Markdown converter options were moved to their 6.x equivalents with the same behaviour (the link URI-scheme allow-list is unchanged). Other small output differences you may see: `&amp;` in text now renders as `&`, and some blank-line and non-breaking-space spacing differs.
- **`SkipSettingsDoctype` no longer drops the request-log table** (#4). `AiVisibility:Migrations:SkipSettingsDoctype: true` used to remove the whole package migration plan, so the `aiVisibilityRequestLog` table behind the AI Traffic dashboard was never created. The flag now skips only the settings doctype and the exclusion composition; the table is always created.
- **"Exclude from LLM exports" now sits in an "AI Visibility" tab** (#7). On document types that use tabs, the checkbox no longer lands in an automatic "Generic" tab — the composition's "LLM exports" group is now inside its own **AI Visibility** tab. Applies to new installs, and to existing installs whose composition is unedited (see migration notes).
- **No more backoffice console output** (#3). The leftover template entry point that logged to the browser console on every backoffice load has been removed.
- **Member-protected pages and custom `IExclusionEvaluator`s now govern `/llms.txt` and `/llms-full.txt`.** Both manifests now make every per-page exclusion decision through `IExclusionEvaluator`, like the other surfaces. Pages behind Umbraco Public Access, which were already excluded from the `.md` route, are now also left out of both manifests, and a custom evaluator you register now excludes pages from the manifests too.

### Changed

- **Dependencies:** ReverseMarkdown 5.3.0 → **6.3.0**, which requires AngleSharp **1.5.2** (up from 1.4.0). Both flow to your site as package dependencies. If you have a custom `IMarkdownContentExtractor` or `IContentRegionSelector` that uses ReverseMarkdown or AngleSharp directly, it now compiles against these versions — ReverseMarkdown 6 marks several 5.x `Config` options obsolete.
- **AI-crawler list refreshed** from upstream [`ai.robots.txt`](https://github.com/ai-robots-txt/ai.robots.txt): 43 tokens added (including `Claude-Agent`, `Codex`, `KimiBot`, `MistralAI-Training` and `xAI-Grok`), none removed. The new tokens show as "Unclassified" in the robots audit and are not counted as AI traffic on their own until a later release classifies them; a user agent that also contains an already-classified token (for example `Diffbot-User`, which contains `Diffbot`) is still counted under that token.
- **Build:** when the upstream AI-crawler list has changed since the reviewed snapshot, an online build now **warns** and embeds the committed snapshot instead of failing. Only relevant if you build the package from source.

### Documentation

- [`docs/v13-support.md`](docs/v13-support.md), the README and the v13 Marketplace listing state the v13 end of support.
- [`docs/getting-started.md`](docs/getting-started.md) has a new "Upgrading to v1.3" section, plus updated uSync coexistence and per-page exclusion sections.
- [`docs/dependency-status.md`](docs/dependency-status.md) lists the extraction dependencies and refreshes the transitive advisory list.
- Source paths across the docs now point at the shared `Umbraco.Community.AiVisibility.Core` project; full headless support is now planned for v1.4.

### Migration from v1.2.1

Drop-in upgrade for v17 sites — no configuration change required. Things to know:

- **Hard-refresh the backoffice once after upgrading** (Ctrl/Cmd + Shift + R). A browser that had the backoffice open on 1.2.1 may have cached the old bundle entry, which imports a file that no longer ships.
- **If you run with `SkipSettingsDoctype: true`:** the package migration now runs on upgrade. It creates the `aiVisibilityRequestLog` table and records the settings-doctype step as skipped, so turning the flag off later will **not** create the doctype or composition — create or import them yourself (for example with uSync).
- **Exclusion tab move (#7):** on the first boot after upgrading, the composition's "LLM exports" group moves into an "AI Visibility" tab, but only if the **AI Visibility Exclusion (composition)** is unedited (a customised composition is left alone and the reason is logged). Page values are kept, so excluded pages stay excluded. Document types with no tabs of their own then show their existing properties under a "Generic" tab next to "AI Visibility" — drag the group back to the root of the composition if you prefer. `SkipSettingsDoctype: true` skips the move.
- **uSync users:** the tab move changes the composition's containers, so it shows as a uSync difference. Export and commit the moved composition from one environment and let the others import it, rather than letting an older export put the group back — or keep `SkipSettingsDoctype: true` and make the change in uSync yourself.
- **Manifests:** check `/llms.txt` and `/llms-full.txt` after upgrading if you use Public Access or a custom `IExclusionEvaluator` — pages they exclude no longer appear there. The manifests now call your evaluator when they rebuild, so a custom evaluator that throws makes `/llms.txt` or `/llms-full.txt` return `500` on that rebuild (before 1.3 the manifests never called it).
- **Custom extractors** using ReverseMarkdown or AngleSharp: rebuild against ReverseMarkdown 6.3.0 / AngleSharp 1.5.2 (see Changed).

## [v1.2.1] — 2026-08-18: Internals-visibility grant (no runtime change)

Patch release — a **build-time visibility grant only**. No runtime behaviour changes, no new public API, no config keys added or removed, no schema or migration changes. Both packages are drop-in upgrades from v1.2.0.

Bullets are grouped by which package line they affect: **Both:** applies to v17 and v13, **v17:** to the flagship package only, **v13:** to the new lite SKU only.

### Changed

- **Both:** The shared `Umbraco.Community.AiVisibility.Core` assembly now grants `InternalsVisibleTo` to a single named companion package (`GeoLoop.Umbraco`), so it can consume the internal page-render seam in-process rather than re-implementing it. This is a **compile-time visibility grant, not a public API commitment** — the granted types (`IPageRendererStrategy`, `PageRenderResult`, `PageRenderStatus`) remain `internal`, remain undocumented as an extension point, and remain free to change shape in any future release without a major-version bump. They are **not supported for general consumption**; no other assembly gains access, and nothing an adopter can reference is affected.
- **v13:** No functional change. Version bumped to keep the v13 and v17 packages in the version lockstep established in v1.2.0 — the v13 package bundles the same `Core` assembly, so its shipped bits do change even though its behaviour does not.

### Documentation

- **Both:** [`docs/extension-points.md`](docs/extension-points.md) now lists `IPageRendererStrategy` under **"Other surfaces (no public extension)"**, stating plainly that the interface is internal and cannot be implemented by adopters, and pointing at the `AiVisibility:RenderStrategy:Mode` configuration setting as the supported way to choose between the shipped Razor / Loopback / Auto strategies.

### Migration from v1.2.0

- **v17 and v13 adopters:** drop-in upgrade — no action required. Same behaviour, same configuration, same database schema, same public API as v1.2.0.

## [v1.2.0] — 2026-08-18: Umbraco v13 lite SKU (both packages ship in lockstep)

This release adds a second package line — **`Umbraco.Community.AiVisibility.V13`** for Umbraco 13 / .NET 8 — shipped in version lockstep with the flagship v17 package. Both packages now share a single content-extraction engine. The v17 package's runtime behaviour is unchanged from v1.1.2.

Bullets are grouped by which package line they affect: **Both:** applies to v17 and v13, **v17:** to the flagship package only, **v13:** to the new lite SKU only.

### Added

- **v13:** First release of **`Umbraco.Community.AiVisibility.V13`**, a "lite" SKU targeting **Umbraco 13 / .NET 8**. It ships the platform-agnostic surfaces — per-page Markdown at `/{url}.md`, `/llms.txt` + `/llms-full.txt` manifests, `Accept: text/markdown` content negotiation, the `Link: rel="alternate"; type="text/markdown"` discoverability header + `<llms-link />` / `<llms-hint />` TagHelpers, the robots.txt audit Health Check, and the AI-traffic request log. Install with `dotnet add package Umbraco.Community.AiVisibility.V13`.
- **Both:** New [`docs/v13-support.md`](docs/v13-support.md) — a capability matrix (what the v13 lite SKU ships vs the v17 package), the .NET 8 support-window framing, and the v13-vs-v17 recurring-job-coordination difference.
- **Both:** The two packages now have cross-linked Umbraco Marketplace listings, so a site on Umbraco 13 is pointed at the v13 package and a site on Umbraco 17 at the flagship package automatically.

### Changed

- **v17:** **No adopter-visible behaviour change.** Internally, the extraction / `llms.txt` / request-log / robots-audit engine was extracted into a shared `Umbraco.Community.AiVisibility.Core` library (compiled into the package DLL, not a separate NuGet dependency) so both SKUs run one engine. The v17 package is behaviourally equivalent to v1.1.2.
- **v13:** The v13 package requires Umbraco **13.15.0 or newer** on the Umbraco 13 LTS line. Running the latest available 13.x patch is recommended so you pick up the newest framework security fixes (the Umbraco dependency is a minimum floor, so an up-to-date 13.x site resolves forward automatically).
- **Both:** Refreshed the bundled AI-crawler list from upstream [`ai.robots.txt`](https://github.com/ai-robots-txt/ai.robots.txt). The robots.txt audit Health Check now recognises around 16 additional AI crawlers (including Cursor, Kimi, TongyiBot, ExaSearchBot, and amazon-QBusiness) and drops one deprecated entry.

### v13 expectations (read before installing the lite SKU)

- **No Backoffice dashboards, no Management API.** The v13 lite SKU has no **Settings → AI Visibility** or **Settings → AI Traffic** dashboards. Configure via `appsettings.json` under `AiVisibility:`; read the `aiVisibilityRequestLog` table directly via SQL. The Backoffice dashboards remain exclusive to the v17+ package.
- **Best-effort recurring jobs.** On v13, the robots-refresh and log-retention jobs are best-effort (gated on `ServerRole.SchedulingPublisher || Single`), not the exactly-once coordination the v17 package gets from Umbraco's distributed background jobs. Single-server installs run normally; load-balanced v13 deployments may run a job on more than one node. Log retention is an idempotent `DELETE`; robots refresh is last-write-wins cache state — a duplicate cycle is wasteful (a second `/robots.txt` fetch per hostname), not corrupting. See [`docs/v13-support.md`](docs/v13-support.md).
- **Installing both SKUs on one site is unsupported.** Pick the package that matches your Umbraco major.

### Migration from v1.1.2

- **v17 adopters:** drop-in upgrade — no action required. No config keys added or removed, no API changes, no breaking changes.
- **v13 adopters:** this is a new package. On an Umbraco 13 / .NET 8 site, `dotnet add package Umbraco.Community.AiVisibility.V13`. First boot runs the migration (creates `aiVisibilityRequestLog`) and auto-registers the `<llms-link />` TagHelper, same as the v17 package.
- **Building from source:** the repo requires the **.NET 10 SDK** to build (it down-targets net8.0 cleanly; the .NET 8 SDK alone cannot build the net10.0 targets). The .NET 8 runtime is only needed to *run* the v13 package.

## [v1.1.2] — 2026-05-30: Agency-site correctness + adoption friction

Patch release — three correctness/defaults fixes surfaced when integrating v1.1.1 into a real agency-built Umbraco 17.4 site. No new features, no API changes, no breaking changes.

### Fixed

- **Auto-strategy now falls back to Loopback on view-activation hijacks**, not just model-binding hijacks. The `RenderController.CurrentTemplate(customViewModel)` pattern (a common agency convention where the view declares `@model CustomViewModel`) used to surface as `InvalidOperationException` from `RazorPagePropertyActivator.Activate`, which the Auto strategy classified as permanently-failed. Now it's recognised as a hijack and Loopback handles it. Pure widening of the predicate — no other Razor failure modes are affected. Restore the previous behaviour by pinning `AiVisibility:RenderStrategy:Mode = Razor`.

### Added

- **MSBuild target auto-registers the `<llms-link />` TagHelper.** Installing the package now ensures `@addTagHelper Umbraco.Community.AiVisibility.LlmsTxt.*, Umbraco.Community.AiVisibility` exists in `Views/_ViewImports.cshtml`. Idempotent on existing projects (any directive referencing the `Umbraco.Community.AiVisibility` assembly is treated as already-registered; no duplicate appended); creates the file on a fresh `dotnet new umbraco` project. You may see `Views/_ViewImports.cshtml` modified in `git status` after the first build — this is expected. See README + [`docs/getting-started.md`](docs/getting-started.md) install sections for details.

### Changed

- **`LoopbackUrlResolver` now prefers HTTPS over HTTP when both Kestrel bindings are observed.** Previously the resolver picked HTTP first, which deterministically clashed with `WebApplication.CreateBuilder`'s auto-registered `UseHttpsRedirection` on default `dotnet new umbraco` launchSettings (every loopback request 307'd to HTTPS). HTTPS-first matches the dominant production deployment shape. Single-binding deployments (HTTP-only containers with TLS terminated upstream; HTTPS-only deployments) are unaffected. The `LoopbackBaseUrl` override remains the escape hatch.
- **[`docs/data-attributes.md`](docs/data-attributes.md) TagHelper setup section** updated to document the auto-registration (the manual `@addTagHelper` instruction is no longer needed for the typical adopter path; the architectural rationale paragraph explaining the namespace-scoped choice stays as load-bearing context).

### Migration from v1.1.1

- No action required for the three fixes themselves. The existing `AiVisibility:RenderStrategy:Mode` + `AiVisibility:RenderStrategy:LoopbackBaseUrl` config keys remain the canonical escape hatches if the new defaults don't fit a specific deployment.
- **Opt-out for the new TagHelper auto-registration:** set `<AiVisibilityDisableTagHelperAutoImport>true</AiVisibilityDisableTagHelperAutoImport>` in `Directory.Build.props` or the consuming `csproj` if you need a strict-clean-tree CI workflow, run an `Areas/*` view layout where the project-root `Views/_ViewImports.cshtml` doesn't apply, or want to manage the `@addTagHelper` directive yourself. Adopters who opt out are responsible for manually adding the directive — see [`docs/getting-started.md`](docs/getting-started.md) for the canonical form.

## [v1.1.1] — 2026-05-12: Marketplace + docs polish (no code changes)

Patch release — same DLL, same Vite bundle, same DI graph, same config schema as v1.1.0. Refreshes the package's adopter-facing description text (csproj `<Description>` + Marketplace listing description), prunes Evil Martians wording across xmldoc / docs / README, refreshes the adopter docs against the v1.1.0 surface, and moves maintainer-only docs out of the public `docs/` tree so the adopter docs surface stays focused.

### Changed

- **csproj `<Description>`** extended to mention the dual-strategy renderer ("works on clean Umbraco installs and agency-built sites that hijack Razor with custom view models"). v1.1.0 shipped the dual-strategy feature; the Description that appears on the NuGet listing card still described the v1.0.x surface.
- **`umbraco-marketplace.json` Description** trimmed from a ~190-word wall-of-text paragraph to a single one-line teaser. The Marketplace renders the description card as one paragraph regardless of `\n\n` separators in the JSON; the detailed content lives in the README below the card. Took effect ~2h after push via the Marketplace's standard JSON refresh cadence (no NuGet republish needed for that surface).
- **Evil Martians references stripped** from xmldoc ([`LlmsHintTagHelper.cs`](Umbraco.Community.AiVisibility/LlmsTxt/LlmsHintTagHelper.cs)), the README, and the adopter docs. New wording uses package-neutral language ("the 'user pastes a URL into a chat' scenario") rather than referencing an external blog post.
- **Adopter docs refreshed** for v1.1.0 surfaces — small consistency + cross-reference updates across [`docs/architecture.md`](docs/architecture.md), [`docs/data-attributes.md`](docs/data-attributes.md), [`docs/dependency-status.md`](docs/dependency-status.md), [`docs/extension-points.md`](docs/extension-points.md), [`docs/getting-started.md`](docs/getting-started.md), [`docs/headless.md`](docs/headless.md), [`docs/robots-audit.md`](docs/robots-audit.md). README polish alongside.

### Removed (from public `docs/`)

- **`docs/maintenance.md`**, **`docs/marketplace-listing-checklist.md`**, **`docs/release-checklist.md`** — maintainer-only operational docs moved out of the public adopter docs tree. The adopter docs surface stays focused on what adopters actually need; contributors and forkers can find these elsewhere in the repo's history.

### Notes

- **No code behaviour changes.** The compiled package DLL is byte-identical to v1.1.0 except for the xmldoc text change in `LlmsHintTagHelper.cs` (xmldoc comments don't affect IL; the difference is the embedded xmldoc XML resource).
- **NuGet republish required** because the README, csproj `<Description>`, xmldoc, and embedded resources ship inside the `.nupkg` and are immutable post-publish. Adopters installing via `dotnet add package Umbraco.Community.AiVisibility` from v1.1.1 onward see the refreshed README + Description card on NuGet and the Marketplace.

### Migration from v1.1.0

- No action required. Runtime behaviour is identical; no config keys added or removed; no breaking changes.

## [v1.1.0] — 2026-05-12: Dual-strategy renderer for hijacked pages

This release adds an HTTP loopback render path for sites that hijack the Razor pipeline (agency-built sites with custom non-`IPublishedContent` view models), driven by a new `AiVisibility:RenderStrategy` config block. The default `Auto` mode tries the in-process Razor render first and falls back to loopback automatically — clean Umbraco installs that worked under v1.0.x see no behavioural change. Member-protected pages are now correctly excluded from all Markdown surfaces (a latent v1.0.x bug fix).

### Added

- **`AiVisibility:RenderStrategy:Mode`** — new top-level config key (`Auto` / `Razor` / `Loopback`, default `Auto`). Controls how the package renders a page for Markdown extraction. Backwards-compatible: clean sites that worked under v1.0.x see no change under the new `Auto` default. See [`docs/configuration.md`](docs/configuration.md#aivisibilityrenderstrategy--page-rendering-for-hijacked-content) for the full key reference and [`docs/getting-started.md`](docs/getting-started.md) § Rendering strategies for hijacked pages for adopter guidance on when to pin each mode.
- **`AiVisibility:RenderStrategy:LoopbackBaseUrl`** — new optional config key (`string?`, default `null`). Escape hatch for the loopback transport target when `IServerAddressesFeature` autodetection fails (containers, reverse-proxy topologies, multi-tenant hosting). Format is scheme + authority only (e.g. `http://127.0.0.1:8080`). Malformed values surface lazily as `InvalidOperationException` at the first loopback render — adopters pinned to `Mode = Razor` with a typo'd value still boot clean.
- **HTTP loopback render path** — for hijacked pages where the controller binds a custom non-`IPublishedContent` view model, the package now issues an in-process HTTP loopback request to the canonical published URL, parses the resulting HTML, and converts to Markdown. Decouples TCP transport target from the outbound `Host:` header so multi-site `IDomainService` resolution sees the original published host. Loopback uses an `IHttpClientFactory` named client `"AiVisibility.Loopback"` with `AllowAutoRedirect = false` and a recursion guard (`X-AiVisibility-Loopback: 1` header + loopback-IP check) for defence in depth.
- **`Auto` fallback decision cache** — per-`(ContentTypeAlias, TemplateAlias)` in-memory store; the first failed Razor attempt per tuple per process logs a one-time `Warning` (`PageRenderer: Razor → Loopback fallback fired for {Alias} {ContentKey} {Path}`); subsequent renders skip Razor for that tuple until app restart. Tuple key (not doctype-only) ensures alternate templates that render cleanly aren't over-cached as hijacked.
- **Mode is read live** via `IOptionsMonitor<AiVisibilitySettings>` at the top of every render call — flipping `AiVisibility:RenderStrategy:Mode` in `appsettings.json` takes effect on the next render with no restart.

### Fixed

- **Member-protected pages no longer leak login-redirect HTML into Markdown surfaces.** Pages flagged via Umbraco's Public Access feature (member-restricted access) now return `404` from `GET /{path}.md` and are omitted from `/llms.txt` and `/llms-full.txt` regardless of the active `RenderStrategy:Mode`. Latent v1.0.x bug — the previous behaviour rendered the login-redirect HTML as Markdown content for any AI crawler that hit a protected URL. The fix extends the existing `IExclusionEvaluator` chain via `IPublicAccessService.IsProtected(content.Path)`, so it applies to the Razor strategy too (not just the new loopback path).
- **`RenderStrategy:Mode = Auto` — non-`ModelBindingException` Razor failures are now cached.** Previously the Auto strategy only cached the `(ContentTypeAlias, TemplateAlias)` decision on `ModelBindingException` (the hijack trigger); every other Razor failure (no template, view not found, structural doctype with no renderable view, Razor compilation issue) propagated without caching. On sites where `/llms-full.txt` iterated many pages sharing the same uncacheable `(doctype, template)` tuple, this caused the Razor render to be re-attempted on every iteration with the same per-tuple log line each time — observed at 1225 retries for 11 unique tuples on a representative agency-built site. The cache now stores two decision types per tuple: hijacked (try Loopback) and Razor-permanently-failed (skip both Razor and Loopback, return the failure). Subsequent renders of an already-failed tuple short-circuit with no retry — the one-time warning log shifts from per-render to per-tuple-per-process.

### Migration from v1.0.x

- No action required. The new `AiVisibility:RenderStrategy` config block is optional; the default `Mode = Auto` preserves v1.0.x behaviour on clean Razor-template sites.
- If you previously hit `ModelBindingException` on hijacked pages and had AI Visibility's `.md` route disabled or producing empty Markdown, you can now leave `Mode = Auto` (the package will fall back to loopback on hijacks) or pin `Mode = Loopback` to skip the Razor attempt entirely.
- If your site uses Umbraco's Public Access feature for member-restricted content, the member-protected exclusion fix takes effect automatically — previously-leaked login-redirect HTML stops rendering as Markdown content.

## [v1.0.1] — 2026-05-08: Marketplace listing fixes (docs-only)

Patch release — package code is identical to v1.0.0. Fixes the Umbraco Marketplace listing rendering, which is the only adopter-visible surface that needed polish post-launch.

### Fixed

- **README internal links** — every `docs/*.md` and `LICENSE` reference rewritten from a repo-relative path to an absolute `https://github.com/ashallcross/Umbraco.Community.AiVisibility/blob/main/...` URL. The Marketplace listing renderer does not resolve relative paths the way GitHub does (every relative link surfaced as a dead `<a href="">`); absolute URLs render correctly on both GitHub and the Marketplace.
- **`umbraco-marketplace.json` description** — rewritten as a single tight elevator-pitch paragraph (~190 words). The Marketplace renders the description card as one paragraph regardless of `\n\n` separators in the JSON; the multi-paragraph v1.0.0 wording collapsed into one wall of text. The detailed multi-section content lives in the README below the description card.

### Notes

- No code changes; same `Umbraco.Community.AiVisibility.dll`, same Vite bundle, same DI graph.
- NuGet publish required because the README ships inside the `.nupkg` and is immutable post-publish — adopters installing via `dotnet add package Umbraco.Community.AiVisibility` from v1.0.1 onward see the corrected README.
- Marketplace listing description refresh does NOT require a NuGet republish — the Marketplace re-fetches `umbraco-marketplace.json` from the repo's `<PackageProjectUrl>` every 2h (or immediately via the expedite endpoint).

## [v1.0.0] — 2026-05-07: launch readiness

This is the inaugural stable release. It folds a multi-step launch-readiness pass — correctness fixes from external code review, launch hygiene + packaging + docs polish, the package rename, and the NuGet + Marketplace ship — into a single big-bang version entry.

### Added

- **`umbraco-marketplace.json`** at repo root — Marketplace listing JSON validated against `https://marketplace.umbraco.com/umbraco-marketplace-schema.json` at submission time. Title `"AI Visibility for Umbraco"`, primary `Category: "Artificial Intelligence"`, alternate `"Search"`, `LicenseTypes: ["Free"]`, `PackageType: "Package"`, full `AuthorDetails` block.
- **`docs/architecture.md`** — adopter-facing summary covering how the package works (template = canonical visual form; render → extract → convert), what's in the box (mapping public surfaces to source folders), the six extension-point seams, lifetime + thread-safety constraints (Singleton vs Transient surfaces), and production deployment notes for load-balanced + split-role installs.
- **`docs/getting-started.md` § Prerequisites** — .NET 10.0+, Umbraco v17.3.2+, Node.js ≥ 24.11.1 (for source rebuilds only — NuGet adopters do not need Node).
- **`docs/getting-started.md` § "For editors"** — Backoffice user guide: Settings dashboard, AI Traffic dashboard, Robots audit Health Check, "What you DON'T need to do" anti-FAQs.
- **`docs/configuration.md` § "Migrating from a pre-v1 install"** — exhaustive old → new mapping table for every config key (`LlmsTxt:* → AiVisibility:*`), envvar prefix (`LlmsTxt__ → AiVisibility__`), cache prefix (`llms: → aiv:`), header prefix (`X-Llms- → X-AiVisibility-`). Adopters find/replace mechanically.
- **`docs/release-checklist.md` § "v1 cross-cutting non-functional + architectural-requirement audit"** — one row per non-functional requirement and architectural requirement with file path / commit SHA / test name / screenshot / doc-link evidence.
- **`docs/release-checklist.md` § "IValidateOptions sweep"** — audit table with one row per `AiVisibility:*` settings sub-block (validator shipped vs `no invariants worth encoding` justification).
- **`docs/screenshots/`** — 4-6 static PNG screenshots covering the Settings dashboard, AI Traffic dashboard (populated + empty states), Robots audit Health Check, sample `/llms.txt` output, sample `.md` output. Demo gif/video deferred to a follow-up release.
- **`Configuration/LogRetentionSettingsValidator`** — `internal sealed`, `IValidateOptions<AiVisibilitySettings>`. Encodes invariants on `LogRetention`: `DurationDays >= 1` OR `<= 0` for disable; `RunIntervalHours >= 1` OR `<= 0` for disable; `RunIntervalSecondsOverride >= 1` OR `null` for unset. Registered via `services.TryAddEnumerable(ServiceDescriptor.Singleton<…>)` in `NotificationsComposer`. Paired tests + `AppendedNotReplaced` registration test + `Compose_StartupValidation_NoCaptiveDependency` lifetime gate.
- **`Configuration/RobotsAuditorSettingsValidator`** — `internal sealed`. Invariants on `RobotsAuditor`: `RefreshIntervalHours >= 1` OR `<= 0` for disable; `FetchTimeoutSeconds >= 1`; `DevFetchPort` in `[1, 65535]` when set; `RefreshIntervalSecondsOverride >= 1` OR `null` for unset. Registered in `RobotsComposer`.
- **`Configuration/RequestLogSettingsValidator`** — `internal sealed`. Invariants on `RequestLog`: `QueueCapacity >= 64` (matches consumption-time clamp); `BatchSize >= 1`; `MaxBatchIntervalSeconds >= 1`; `OverflowLogIntervalSeconds >= 5`. Registered in `NotificationsComposer`.
- **`Configuration/LegacyConfigurationProbe`** — `IHostedService` that scans `IConfiguration` at boot for residual `LlmsTxt:` keys (left over from pre-1.0 installs) and emits a single `LogLevel.Warning` line listing the stale keys. **Warn-loud, no shim** — the package does NOT honour the old keys at runtime; silent fall-back to defaults for any unmigrated key is the intentional shape (the no-shim principle). Wired through the new `AiVisibilityComposer`.
- **csproj v1 metadata bump**: `<Version>0.1.0-alpha → 1.0.0`, `<Title>` → `"AI Visibility for Umbraco"`, NEW `<PackageIcon>icon.png`, NEW `<None Include="..\icon.png" Pack="true" PackagePath="\" Condition="Exists('..\icon.png')" />` pack item.
- **`icon.png`** at repo root (~512×512 placeholder PNG, charcoal-navy + white "AIV" monogram).
- **README badges**: NuGet version + CI status + Umbraco Marketplace listing alongside the existing Apache-2.0 license badge.
- **`NOTICE`** — Apache-2.0 third-party attribution audit verified post-pack: only `Umbraco.Community.AiVisibility.dll` ships under `lib/net10.0/`, transitive deps resolve adopter-side per `Microsoft.NET.Sdk.Razor`. `SmartReader` (Apache-2.0) attribution present; `AngleSharp` + `ReverseMarkdown` (MIT) do not require NOTICE entries.
- **Source-map exclusion** in `vite.config.ts` — production-default-off for `.map` files; `VITE_INCLUDE_SOURCEMAP=true` env var enables source maps for maintainer debugging.
- **`authenticated-fetch.ts`** Bellissima utility — bearer-token fetch helper unifying both dashboards' auth shape via `UMB_AUTH_CONTEXT.getOpenApiConfiguration()`. Strips both casings of `Authorization` from caller `options.headers` before merge so callers cannot override the helper's bearer-auth contract.
- **IPv6 host normalisation** rewrite in `NormaliseHost` — RFC 5952-compliant: lowercases the hex digits, strips the embedded zone-id (`%eth0`), preserves square brackets in URI form, normalises double-colon shorthand. Backed by parameterised tests covering the well-known IPv6 forms.
- **`docs/configuration.md`** — exhaustive `AiVisibility:` config-key reference: top-level + `LlmsTxtBuilder` + `LlmsFullScope` + `LlmsFullBuilder` + `Hreflang` + `DiscoverabilityHeader` + `ContentSignal` + `RobotsAuditor` + `RequestLog` + `LogRetention` + `Analytics` + `Migrations`. Each key gets type, default, valid range, what reads it, and "set this when you want to…" use case.
- **`docs/multi-site.md`** — adopter reference for hostname → root resolution: `IDomainService.GetAll(true)` matching, multi-`IDomain` deduplication for the AI Traffic dashboard, hreflang variant linking, catch-all + wildcard `*<rootId>` distinction.
- **`docs/release-checklist.md`** — pre-release verification + release execution + post-release sections.
- **`docs/dependency-status.md`** — living catalogue of NU1902/NU1903 vulnerability warnings + CS0618 obsolete-API call-sites with target migration windows (Umbraco 18 + Umbraco 19).
- **README rewrite** — full marketplace-grade adopter onboarding: compatibility table, install command, zero-config quick-start, "What you get" feature table, license + contribution notes, links to every `docs/` page.
- **`docs/marketplace-listing-checklist.md`** — canonical Umbraco Marketplace docs distillation. Covers csproj field requirements, Marketplace JSON authoring, expedite curl, validate.umbraco.com, listing-live confirmation. Cross-referenced from `docs/release-checklist.md`.

### Changed (BREAKING — package rename)

This is the **breaking-rename release**. Every adopter-facing identifier prefix carrying `LlmsTxt`, `LlmsTxt.Umbraco`, or `llms` was renamed in one big-bang step pre-1.0:

| Before | After |
|---|---|
| Package ID `LlmsTxt.Umbraco` | `Umbraco.Community.AiVisibility` |
| Root namespace `LlmsTxt.Umbraco.*` | `Umbraco.Community.AiVisibility.*` |
| Config section `LlmsTxt:` | `AiVisibility:` |
| Cache key prefix `llms:` | `aiv:` |
| HTTP header prefix `X-Llms-` | `X-AiVisibility-` |
| Backoffice manifest alias prefix `Llms.<Type>.<Name>` | `AiVisibility.<Type>.<Name>` |
| Backoffice custom-element tag prefix `<llms-...>` (only the dashboard tags — `<llms-ai-traffic-dashboard>` etc.) | `<aiv-...>` (`<aiv-ai-traffic-dashboard>`, `<aiv-settings-dashboard>`) |
| Settings doctype alias `llmsTxtSettings` | `aiVisibilitySettings` |
| DB table `llmsTxtRequestLog` | `aiVisibilityRequestLog` |
| Backoffice route prefix `/umbraco/management/api/v1/llmstxt/...` | `/umbraco/management/api/v1/aivisibility/...` |
| RCL static-asset path `App_Plugins/LlmsTxtUmbraco/` | `App_Plugins/UmbracoCommunityAiVisibility/` |
| Vite entry-bundle filename `llms-txt-umbraco.js` | `umbraco-community-aivisibility.js` |
| HTTP client name `LlmsTxt.RobotsAudit` | `AiVisibility.RobotsAudit` |
| Health Check root GUID | rotated 2026-05-06 (rationale: identity reset on rename) |

- **`AiVisibilityPackageMigrationPlan`** — extends the pre-rename migration plan (key + state-record GUIDs preserved per migration immutability) with one new `RenameRequestLogTable_2_0` step that renames `llmsTxtRequestLog → aiVisibilityRequestLog` (idempotent table-rename via `DatabaseSchemaCreatorFactory`).

### Changed (correctness fixes from external code review)

- **`LlmsRequestLogDrainHostedService` Subscriber-role behaviour** — drainer now starts (not skips) when `IServerRoleAccessor.CurrentServerRole == Subscriber`, matching the original design intent. Pre-fix, subscribers silently dropped writes.
- **Culture-aware URL provider** in the Markdown extraction pipeline — multi-culture adopters now receive the correct URL per culture for canonical-URL emission, content-negotiation alternate URLs, and `/llms.txt` link emission.
- See commit history for the additional correctness patches landed in the same review pass.

### Changed (v1 metadata + IValidateOptions sweep)

- **`Umbraco.Community.AiVisibility.csproj`** — `<Version>1.0.0`, `<Title>` "AI Visibility for Umbraco", `<PackageIcon>icon.png`, `<None Include="..\icon.png">` pack item.
- **`NotificationsComposer`** — registers `LogRetentionSettingsValidator` + `RequestLogSettingsValidator` via `services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<…>, …>())` (many-to-one shape — coexists with the existing `AiVisibilitySettingsValidator` for `Analytics`).
- **`RobotsComposer`** — registers `RobotsAuditorSettingsValidator` via the same canonical shape.
- **Hey API client deletion** — the auto-generated TypeScript HTTP client was deleted; both dashboards consume Management API endpoints via the new `authenticated-fetch.ts` helper directly. Removes the `Client/src/api/` build-time tooling churn.

### Migration from pre-1.0

**If you're upgrading from a v0.x pre-release install carrying environment variable or `appsettings.json` overrides under the legacy `LlmsTxt:` prefix, the package will warn-loud at boot but NOT honour the old keys.** Pre-1.0 "no shim" principle: silent fall-back to defaults is the runtime behaviour for any unmigrated key.

The package's `LegacyConfigurationProbe` runs once at host startup and emits a `LogLevel.Warning` listing the stale keys — point your structured-logging surface (Application Insights, Serilog file sink, console) at the warning text to discover what to migrate.

For the exhaustive old → new mapping (config keys, envvar prefixes, cache prefixes, header prefixes), see [`docs/configuration.md` § "Migrating from a pre-v1 install"](docs/configuration.md). The mapping is finite — adopters find/replace mechanically.

**Public external contracts are PRESERVED through the rename.** Adopters who only consume routes via HTTP (`*.md` URLs, `/llms.txt`, `/llms-full.txt`, `Accept: text/markdown` content negotiation, `Link: rel="llms-txt"` headers, `<link rel="alternate" type="text/markdown" …>` HTML markup, `data-llms-content` / `data-llms-ignore` extraction-region attributes) see ZERO changes. The `<llms-link />` and `<llms-hint />` Razor TagHelper element names are also retained — they sit in adopter `_ViewImports.cshtml` files and consuming Razor views; renaming would force adopters to edit every consuming view.

### Architectural decisions

- **Big-bang rename pre-1.0.** The rename absorbed every adopter-facing identifier shift in a single release pre-v1. Splitting the rename across multiple releases would have produced a longer migration path for adopters who happened to install pre-1.0 vs post-1.0. The big-bang shape closes the migration window in one step.
- **Package rename via the v1.0.0 ship, not a separate v0.11 entry.** The CHANGELOG preamble at line 3 is the file-level descriptor that reflects the current package name (`Umbraco.Community.AiVisibility`). Per-entry sub-sections (v0.10 down) are immutable historical record — they document what types and config keys were called at the time. Historical accuracy beats post-hoc consistency for archived entries.
- **`IValidateOptions<T>` sweep via `TryAddEnumerable` (NOT `TryAddSingleton`).** Many-to-one shape — multiple validators against the same `IValidateOptions<T>` coexist. `TryAddSingleton` would replace, breaking the canonical contract. v1.0.0 extends the contract to three more validators (LogRetention / RobotsAuditor / RequestLog) without touching the existing `AiVisibilitySettingsValidator` (Analytics) — colocated with consumer composers per the package's Configuration & DI conventions.
- **`umbraco-marketplace` token first in semicolon-separated `<PackageTags>`.** Marketplace pickup looks for this exact token in the package's tags; the Marketplace JSON fields complement (not replace) the csproj tags.
- **Marketplace listing primary `Category: "Artificial Intelligence"`, alternate `"Search"`.** The package's value-prop is making content visible *for* AI search engines — `"Search"` reaches the second-most-relevant audience after AI itself.
- **Demo media downgrade**: v1.0.0 ships static screenshots only. A 30-60s screen-capture demo is deferred to a follow-up release.
- **Author's-call validators**: shipped 3 mandatory (`LogRetentionSettingsValidator`, `RobotsAuditorSettingsValidator`, `RequestLogSettingsValidator`) + recorded `no invariants worth encoding` justifications for the optional ones in [`docs/release-checklist.md` § "IValidateOptions sweep"](docs/release-checklist.md). Coverage targets are CEILINGS, not floors — only encode invariants that catch real operator typos at boot.

### Tests

- **Test suite green throughout the launch-readiness pass.** Pre-rename baseline: 745. Post-rename: 747 (+2 net new for `LegacyConfigurationProbe`). Post-launch-hygiene: 755 (+8 net new for IPv6 NormaliseHost parameterised cases). v1.0.0 adds approximately 25 NEW tests for the IValidateOptions sweep (paired tests per validator + `AppendedNotReplaced` registration test + `StartupValidation_NoCaptiveDependency` lifetime gate per the canonical DI test contract).

### Non-breaking notes

- **The package rename is the only breaking change in v1.0.0.** Adopters carrying envvar / config overrides under the legacy `LlmsTxt:` prefix see warnings at boot + silent fall-back to defaults at runtime.
- **HTTP-route adopters see ZERO changes.** Public external contracts (`/llms.txt`, `/llms-full.txt`, `*.md` routes, `Accept: text/markdown` content negotiation, `Link: rel="llms-txt"` header value, `data-llms-content` / `data-llms-ignore` extraction-region attributes, `<link rel="alternate" type="text/markdown" …>` HTML markup, `<llms-link />` and `<llms-hint />` Razor TagHelper elements) are preserved through the rename.

## [v0.10] — AI Traffic Backoffice dashboard + Management API + permissions

### Added

- **AI Traffic Backoffice dashboard** — second dashboard tile under `Umb.Section.Settings` alongside the prior "LlmsTxt" Settings tile. Manifest alias `Llms.Dashboard.AiTraffic`, custom element tag `<llms-ai-traffic-dashboard>`, weight 90 (Settings tile @100 renders first). Read-only mini-analytics surface backed by the `llmsTxtRequestLog` table.
- **`LlmsAnalyticsManagementApiController`** — sealed; routes to `/umbraco/management/api/v1/llmstxt/analytics/...` via `[VersionedApiBackOfficeRoute("llmstxt/analytics")]`. Four GET actions:
  - `GET /requests` — paginated rows ordered `createdUtc DESC, id DESC`. Query parameters: `?from=` / `?to=` (ISO-8601 UTC, explicit timezone designator required); `?class=` (repeated, validated against `UserAgentClass` enum names); `?page=` (1-based) / `?pageSize=` (clamped to `[1, MaxPageSize]`). Surfaces `X-Llms-Range-Clamped: true` header when range exceeds `MaxRangeDays`. Surfaces `totalCappedAt` body field when total in-range rows exceed `MaxResultRows`.
  - `GET /classifications` — distinct UA classifications with at least one row in range, sorted by descending count. Drives the chip-toggle source so editors never see chips with zero matching rows.
  - `GET /summary` — single-row aggregate (count + first-seen + last-seen). Feeds the dashboard's "Showing N requests from X to Y" header line.
  - `GET /retention` — one-shot read of `LlmsTxt:LogRetention:DurationDays` for the retention-aware empty-state hint.
  - All four gated by `[Authorize(Policy = AuthorizationPolicies.SectionAccessSettings)]`. Bearer-token auth via OpenIddict (cookie-only fetches return 401). 401/403 schemas auto-added by the framework's `BackOfficeSecurityRequirementsOperationFilterBase` — explicit `[ProducesResponseType(401|403)]` deliberately omitted.
- **Lit dashboard element** `LlmsAiTrafficDashboardElement` (file `llms-ai-traffic-dashboard.element.ts`). `UMB_AUTH_CONTEXT.getOpenApiConfiguration()` bearer-token fetches; AbortController-per-refresh prevents stale state mutation on rapid filter changes; native `<input type="date">` date-range pickers (UUI v17.3.x has no polished date primitive); `<uui-tag>`-based classification chip toggle with semantic colour mapping (AI training/search/user-triggered → primary; AI deprecated → warning; HumanBrowser → positive; CrawlerOther + Unknown → default); `<uui-pagination>` with `Math.min(totalPages, 200)` UI cap (DOM-explosion defence); empty-state with retention-aware hint pulled from `/retention` endpoint.
- **`ILlmsAnalyticsReader`** + **`DefaultLlmsAnalyticsReader`** — testability seam wrapping the three NPoco queries (paged rows, GROUP-BY classification counts, single-row aggregate). Public interface; internal default impl. **NOT a documented public extension point in v1** — adopters who replace `ILlmsRequestLog` with a non-DB sink ship their own dashboard against their own analytics surface.
- **`AnalyticsSettings` configuration block** under `LlmsTxt:Analytics:`. Properties: `DefaultPageSize` (50), `MaxPageSize` (200), `DefaultRangeDays` (7), `MaxRangeDays` (365), `MaxResultRows` (10000). All values are CEILINGS not floors — adopters narrow to suit their host DB sizing.
- **Vite output** — new `llms-ai-traffic-dashboard.element-<hash>.js` chunk (13.11 kB raw / 4.00 kB gzipped) emitted alongside the existing settings dashboard chunk. Both dashboards coexist; bundle output committed to the repo.
- **27 new tests** — `LlmsAnalyticsManagementApiControllerTests` (24 — auth-attribute reflection, GetRequests happy / validation / filtering, GetClassifications, GetSummary, GetRetention, sealed-class assertion, all-actions-are-GET assertion, cancellation, TryParseUtc helper) + `LlmsAnalyticsApiControllerCompositionTests` (1 — `Compose_StartupValidation_LlmsAnalyticsApiController_NoCaptiveDependency` lifetime gate) + `LlmsTxtSettingsDefaultsTests` extension (5 new asserts pinning the Analytics defaults).
- **Documentation.** `docs/getting-started.md` bumps v0.9 → v0.10 with the dashboard section + Analytics config-keys table. `docs/extension-points.md` adds a "Backoffice consumers of `ILlmsRequestLog`" section explaining the read-side caveat for adopters who override the writer with a non-DB sink.

### Changed

- **`NotificationsComposer`** — registers `ILlmsAnalyticsReader → DefaultLlmsAnalyticsReader` Singleton via `TryAddSingleton`. The composer-time hard-validation logic for `ILlmsRequestLog` is unchanged (still enforces `Singleton` lifetime on adopter overrides).
- **`Client/src/bundle.manifests.ts`** — additive import + spread of `dashboardAiTraffic` manifests alongside the existing `dashboardSettings`. The settings dashboard tile is unaffected.

### Architectural decisions

- **Read path bypasses `ILlmsRequestLog`.** `ILlmsRequestLog` is intentionally write-only (`EnqueueAsync` is its only method). The analytics controller queries the host DB's `llmsTxtRequestLog` table directly via NPoco. Pluggable read seam deferred to v1.1+ pending real-adopter demand.
- **Section placement: `Umb.Section.Settings`.** Both dashboards (Settings + AI Traffic) coexist under the same section.
- **Class naming: `LlmsAnalyticsManagementApiController`.** Sibling to the prior `LlmsSettingsManagementApiController`; both under `Controllers/Backoffice/`.

### Tests

- **737/737 passing** (711 baseline → +26 net new this version; +1 Analytics defaults assert in the existing `LlmsTxtSettingsDefaultsTests` fixture brings the total to +27).

### Non-breaking

- **Non-breaking.** The dashboard manifest is additive — the prior "LlmsTxt" Settings tile is unaffected. Adopters upgrading from v0.9 see the new "AI Traffic" tile appear under Settings as soon as they restart.

## [v0.9] — Public notifications + log table + `ILlmsRequestLog` writer + `IUserAgentClassifier`

### Added

- **Three sealed public notifications** in `LlmsTxt.Umbraco.Notifications/`: `MarkdownPageRequestedNotification` (fires from `MarkdownController` + `AcceptHeaderNegotiationMiddleware`), `LlmsTxtRequestedNotification` (fires from `LlmsTxtController`), `LlmsFullTxtRequestedNotification` (fires from `LlmsFullTxtController`, carries `BytesServed`). All implement `Umbraco.Cms.Core.Notifications.INotification`; published fire-and-forget via `IEventAggregator.PublishAsync`. **Skipped on 304 / 404 / 500** so adopter analytics aren't double-counted by revalidation.
- **`IUserAgentClassifier`** Singleton extension point + `DefaultUserAgentClassifier` projecting the `AiBotList` to a coarse 7-value `UserAgentClass` enum (`Unknown`, `AiTraining`, `AiSearchRetrieval`, `AiUserTriggered`, `AiDeprecated`, `HumanBrowser`, `CrawlerOther`). Match priority: AI tokens (longest substring first) → curated non-AI crawlers → browser tells.
- **`ILlmsRequestLog`** Singleton extension point + `DefaultLlmsRequestLog` (process-wide bounded `Channel<LlmsTxtRequestLogEntry>`, `BoundedChannelFullMode.DropOldest`). Adopters override with `services.AddSingleton<ILlmsRequestLog, MyImpl>()`; **composer-time hard-validation throws if a non-Singleton lifetime is registered** — same shape as `IRobotsAuditor`.
- **`DefaultLlmsRequestLogHandler`** — Scoped, subscribes to all three notifications via `INotificationAsyncHandler<T>`. Translates each notification to a `LlmsTxtRequestLogEntry` and forwards via `ILlmsRequestLog.EnqueueAsync`. Short-circuits when `LlmsTxt:RequestLog:Enabled: false` (notifications still fire — the kill switch is on the writer, not on the events).
- **`LlmsRequestLogDrainHostedService`** Singleton hosted service. Drains the channel into `llmsTxtRequestLog` in batches via Infrastructure-flavour `IScopeProvider` + NPoco `Database.InsertBulk`. Boot is never blocked (`Task.Run` pattern). Server-role gate (`SchedulingPublisher` / `Single` only) prevents N front-end servers all writing to shared DB. Tunable batch flush via `LlmsTxt:RequestLog:BatchSize` + `MaxBatchIntervalSeconds`.
- **`LogRetentionJob : IDistributedBackgroundJob`** — recurring exactly-once DELETE of rows older than `LlmsTxt:LogRetention:DurationDays` (default 90). Canonical `Task ExecuteAsync()` parameterless surface. Period clamps via `RunIntervalHours` (default 24h); `Timeout.InfiniteTimeSpan` when disabled (NOT `TimeSpan.Zero`). Concurrent-cycle guard via `Interlocked.CompareExchange`. Emits `LlmsTxt log retention job RUN — InstanceId={InstanceId} CycleStart={CycleStart} RowsDeleted={RowsDeleted}` for two-instance verification.
- **`AddRequestLogTable_1_0 : AsyncMigrationBase`** — chained into the existing `LlmsTxtSettingsMigrationPlan` (key remains `"LlmsTxt.Umbraco"`). Idempotent via `DatabaseSchemaCreatorFactory.Create(db).TableExists("llmsTxtRequestLog")`. Schema-from-annotations via NPoco `[TableName]` + `[Column]` + `[Length]` + `[NullSetting]` + `[Index]` on `LlmsTxtRequestLogEntry`.
- **`NotificationsComposer`** orchestrates the new graph. Registers `TimeProvider.System`, `IUserAgentClassifier`, `ILlmsNotificationPublisher` (the internal helper), `ILlmsRequestLog`, the drainer, the retention job, and three `AddNotificationAsyncHandler<T, DefaultLlmsRequestLogHandler>()` calls. Throws at composition time if `ILlmsRequestLog` is registered with a non-Singleton lifetime.
- **`ILlmsNotificationPublisher`** internal helper centralising the four publication sites' shared work (UA classification, referrer host parsing, exception-isolated `IEventAggregator.PublishAsync`). Not a public extension point — adopters subscribe via `INotificationAsyncHandler<T>` rather than replacing this helper.
- **Configuration keys.** `LlmsTxt:RequestLog:{Enabled, QueueCapacity, BatchSize, MaxBatchIntervalSeconds, OverflowLogIntervalSeconds}`. `LlmsTxt:LogRetention:{DurationDays, RunIntervalHours, RunIntervalSecondsOverride}`. All bounded values clamped at consumption time.
- **Documentation.** New `docs/extension-points.md` (canonical adopter reference for the three notifications + `ILlmsRequestLog` + `IUserAgentClassifier` + cross-links to existing extension points). `docs/getting-started.md` bumps v0.8 → v0.9 with the new surface section + config table. `docs/maintenance.md` extends the two-instance shared-SQL-Server setup with the `LogRetentionJob` exactly-once verification procedure.

### Changed

- **`LlmsTxtSettings.cs`** — added `RequestLog` (`RequestLogSettings`) and `LogRetention` (`LogRetentionSettings`) sub-sections.
- **`LlmsTxt.Umbraco/Persistence/`** — extended with `IUserAgentClassifier`, `DefaultUserAgentClassifier`, `UserAgentClass`, `ILlmsRequestLog`, `DefaultLlmsRequestLog`, `Entities/LlmsTxtRequestLogEntry`.
- **`LlmsTxt.Umbraco/Notifications/`** — new namespace housing the three notifications, `DefaultLlmsRequestLogHandler`, `ILlmsNotificationPublisher`, `DefaultLlmsNotificationPublisher`.
- **`LlmsTxt.Umbraco/Background/`** — added `LlmsRequestLogDrainHostedService` + `LogRetentionJob` alongside the existing `RobotsAuditRefreshJob`.
- **`LlmsTxt.Umbraco/Composers/`** — added `NotificationsComposer`.
- **`LlmsTxtSettingsMigrationPlan.DefinePlan()`** — chained the new `AddRequestLogTable_1_0` step (state-record GUID `9B3D7E4A-2C8F-4F1B-A5E0-7D9B2A6F1C8E`).

### Breaking changes

- **`MarkdownController`, `LlmsTxtController`, `LlmsFullTxtController`, `AcceptHeaderNegotiationMiddleware`** each gained one new constructor parameter (`ILlmsNotificationPublisher`). These types are package-internal surfaces, not public extension seams, but adopters who subclass / service-locate them directly will need to update. Adopters who consume the routes via HTTP only — or who subscribe to notifications via `INotificationAsyncHandler<T>` — need no changes.

## [v0.8] — Robots audit Health Check + build-time AI-bot-list sync

### Added

- **Backoffice Health Check `LLMs robots.txt audit`** at `Settings → Health Check → LLMs`. Auto-discovered via Umbraco's `TypeLoader`; surfaces matched-and-blocked AI crawlers grouped by category (training / search-retrieval / user-triggered / opt-out) with copy-pasteable suggested removals. Read-only — never modifies the host's `/robots.txt`. Stable Health Check ID at `Constants.HealthChecks.RobotsAuditGuid` (do NOT regenerate between releases — Umbraco persists IDs in adopter logs).
- **`IRobotsAuditor` public extension point** (Singleton lifetime). Default implementation `DefaultRobotsAuditor` fetches `/robots.txt` via `IHttpClientFactory`, parses User-agent / Disallow blocks (RFC 9309-tolerant), and cross-references against the embedded AI-bot list. Adopters override via `services.AddSingleton<IRobotsAuditor, MyImpl>()`.
- **Build-time AI-bot-list sync**. New `<Target Name="SyncAiBotList" BeforeTargets="BeforeBuild">` MSBuild target fetches `https://raw.githubusercontent.com/ai-robots-txt/ai.robots.txt/main/robots.txt`, verifies SHA-256 against the pinned `<ExpectedAiBotListSha256>` constant, and embeds the content as `LlmsTxt.Umbraco.HealthChecks.AiBotList.txt`. **SHA mismatch on a successful fetch is a hard build failure** (deliberate; protects against silent feed tampering). Offline / unreachable-source builds fall back to the committed snapshot at `LlmsTxt.Umbraco/HealthChecks/AiBotList.fallback.txt` with a warning.
- **`AiBotList`** Singleton loader with a hand-curated category map for ~80 known AI-crawler tokens. Two deprecated tokens flagged with their modern replacements: `anthropic-ai` → `ClaudeBot`, `Claude-Web` → `ClaudeBot`. Bytespider/Grok robots-noncompliance caveat surfaces in the Health Check description when those tokens are blocked.
- **`StartupRobotsAuditRunner : IHostedService`** — fires the audit once per bound hostname at host startup. Gated on `LlmsTxt:RobotsAuditOnStartup` (default `true`) and `IServerRoleAccessor.CurrentServerRole ∈ { SchedulingPublisher, Single }` (defensive — multi-front-end installs don't all hammer their own origin at boot).
- **`RobotsAuditRefreshJob : IDistributedBackgroundJob`** — recurring exactly-once refresh via Umbraco's host-DB-lock coordination. Period configured by `LlmsTxt:RobotsAuditor:RefreshIntervalHours` (default 24h; set to `0` to disable). Emits `Robots audit refresh job RUN — InstanceId={InstanceId} CycleStart={CycleStart}` log line for two-instance verification.
- **Build-target online + offline code paths** — `dotnet build` exercises the upstream-fetch path by default (verifies SHA against the pinned constant); maintainers can force the offline fallback path locally via `/p:AiBotListSourceUrl=http://localhost:65535/unreachable.txt` to verify the committed snapshot is the embedded resource. **No scheduled SHA-bump** — refresh is maintainer-only (PR review).
- **Configuration keys.** `LlmsTxt:RobotsAuditOnStartup` (default `true`), `LlmsTxt:RobotsAuditor:RefreshIntervalHours` (default `24`), `LlmsTxt:RobotsAuditor:FetchTimeoutSeconds` (default `5`).
- **Documentation.** New `docs/robots-audit.md` (full audit contract), new `docs/maintenance.md` (SHA-refresh process + two-instance shared-SQL-Server manual gate setup). `docs/getting-started.md` bumps v0.7 → v0.8 with the new surface section.

### Changed

- **`Constants.cs`** — added `Constants.HealthChecks.RobotsAuditGuid` and `Constants.Cache.RobotsPrefix`.
- **`LlmsCacheKeys.cs`** — added `RobotsPrefix` constant + `Robots(string? hostname)` helper. The robots-audit cache lives under a different invalidation regime than per-page / manifest caches (rewritten by the refresh job, not by content-cache refresher notifications).
- **`LlmsTxtSettings.cs`** — added `RobotsAuditOnStartup` + `RobotsAuditor` sub-section (`RefreshIntervalHours`, `FetchTimeoutSeconds`).
- **New `LlmsTxt.Umbraco/HealthChecks/` namespace** — `AiBotList`, `AiBotEntry`, `BotCategory`, `IRobotsAuditor`, `DefaultRobotsAuditor`, `RobotsAuditResult`, `RobotsAuditFinding`, `RobotsAuditOutcome`, `RobotsAuditHealthCheck`, `StartupRobotsAuditRunner`.
- **New `LlmsTxt.Umbraco/Background/` namespace** — `RobotsAuditRefreshJob` (introduced ahead of the later `LogRetentionJob`).
- **New `LlmsTxt.Umbraco/Composers/HealthChecksComposer.cs`** — wires `AiBotList` (Singleton), `IRobotsAuditor` (Singleton + `TryAdd*`), `RobotsAuditHealthCheck` (Transient), `StartupRobotsAuditRunner` (HostedService), `RobotsAuditRefreshJob` (Singleton `IDistributedBackgroundJob`).

### Migration

Non-breaking for adopters. The robots audit ships as net-new surface; existing routes, headers, controllers, and DI seams are unchanged. Adopters who want different audit semantics override `IRobotsAuditor` with a Singleton implementation. See [`docs/robots-audit.md` § Custom auditors](docs/robots-audit.md#custom-auditors).

### Notes

- The canonical `IDistributedBackgroundJob` method surface in Umbraco.Cms.Infrastructure 17.3.2 is `Task ExecuteAsync()` (parameterless) — verified against `~/.nuget/packages/umbraco.cms.infrastructure/17.3.2/lib/net10.0/Umbraco.Infrastructure.xml` lines 60-64. The package implements `ExecuteAsync` accordingly.

## [v0.7] — HTTP `Link` discoverability header + Razor TagHelpers + Cloudflare addendum headers

### Added

- **HTTP `Link: rel="alternate"; type="text/markdown"` discoverability header** on every opted-in HTML response. Auto-emitted by a new `DiscoverabilityHeaderMiddleware` registered via `UmbracoPipelineFilter.PostRouting`. Includes idempotent `Vary: Accept`. Headers are flushed via `Response.OnStarting` with a `StatusCode < 300` guard so downstream filters that rewrite to 4xx/5xx don't carry the header onto error responses.
- **`<llms-link />` Razor TagHelper** — emits `<link rel="alternate" type="text/markdown" href="/path.md" />` inside `<head>`.
- **`<llms-hint />` Razor TagHelper** — emits a visually-hidden `<div role="note">` with a body anchor pointing at the Markdown alternate. Visually hidden via the new `.llms-hint` CSS class shipped at `/llms-txt-umbraco.css` (RCL static asset).
- **`X-Markdown-Tokens: <integer>` response header** on every successful 200 Markdown response (omitted on 304 — body-derived). Cloudflare-convention character-based estimate (`Math.Max(1, length / 4)`).
- **`Content-Signal: <directives>` response header** on Markdown responses when configured. Off by default; configurable site-wide and per-doctype under `LlmsTxt:ContentSignal:Default` and `LlmsTxt:ContentSignal:PerDocTypeAlias:<alias>`. Rides 304 responses (RFC 7232 § 4.1 representation-metadata).
- **`ILlmsExclusionEvaluator` public extension seam.** Default implementation `DefaultLlmsExclusionEvaluator` is `public sealed` so adopters can wrap-and-delegate via the DI Decorator pattern. Replaces the previously-duplicated `IsExcludedAsync` private helpers in `MarkdownController` and `AcceptHeaderNegotiationMiddleware`.
- **Configuration keys.** `LlmsTxt:DiscoverabilityHeader:Enabled` (default `true`), `LlmsTxt:ContentSignal:Default` (default `null`), `LlmsTxt:ContentSignal:PerDocTypeAlias:<alias>` (default empty map). All read live via `IOptionsMonitor` — flipping at runtime takes effect on the next request without restart.
- **Documentation.** New `docs/data-attributes.md` covers the full surface — discoverability header, TagHelpers, optional CSS asset, Cloudflare alignment, exclusion-decorator pattern, `curl` verification.

### Changed (BREAKING — pre-1.0)

- **`MarkdownController` constructor signature changed.** Now takes `ILlmsExclusionEvaluator` and `IOptionsMonitor<LlmsTxtSettings>`. The previously-private `IsExcludedAsync` and `TryReadExcludeBool` helpers were removed (logic lifted into the shared evaluator). Adopters who subclass or service-locate the controller directly will fail to compile until they update. The controller is the package's own HTTP surface, not an adopter extension seam — the loud break is by design.
- **`IMarkdownResponseWriter.WriteAsync` gained a 4th positional parameter `string? contentSignal`.** A 3-arg overload remains available as `[Obsolete("Pass null for contentSignal explicitly via the 4-arg overload. This overload is removed in v1.0.")]` and forwards to the 4-arg version with `contentSignal: null`. **Adopters who *call* the interface** keep working with a deprecation warning. **Adopters who *implement* the interface** must add the 4-arg overload — their existing 3-arg implementation is no longer the abstract method on the interface, and they will lose Content-Signal emission until they wire it through.

### Fixed (review patches)

- `MarkdownAlternateUrl.Append("")`, `Append(null)`, and `Append("/")` now collapse to the same root alternate (`/index.html.md`) — previously `Append("")` returned `/.md` (inconsistent with the trailing-slash rule).
- `MarkdownAlternateUrl.Append` no longer hard-codes the `"index.html.md"` literal — uses `Constants.Routes.IndexHtmlMdSuffix`.
- `DiscoverabilityHeaderMiddleware` now uses `IsNullOrWhiteSpace` (not `IsNullOrEmpty`) for the canonical-URL guard so adopter `IPublishedUrlProvider` overrides returning whitespace-only values don't produce mangled `Link` values.
- `DiscoverabilityHeaderMiddleware` now sanitises the alternate URL for CR/LF and `<>` characters to defend against header injection from hostile/buggy `IPublishedUrlProvider` overrides.
- `MarkdownResponseWriter` now sanitises `Content-Signal` for CR/LF before writing to defend against header injection from malformed adopter config.
- `ContentSignalResolver.Resolve` is now defensively null-coalesced against `settings.ContentSignal` and `settings.ContentSignal.PerDocTypeAlias` being explicitly null (init-set property edge case).
- `<llms-link />` / `<llms-hint />` TagHelpers now catch `UriFormatException` around the request-URI build (previously bubbled to the Razor view) and `OperationCanceledException` (suppress output cleanly when the request is aborted mid-render).
- New CSS rules in `/llms-txt-umbraco.css`: `:focus-within`/`:focus-visible` reveal pattern (WCAG 2.4.7 Focus Visible), `@media (forced-colors: active)` hide (some High Contrast modes strip the `clip` rule), `@media print` hide.
- `_ViewImports.cshtml` adopter snippet uses namespace-scoped `@addTagHelper LlmsTxt.Umbraco.TagHelpers.*, LlmsTxt.Umbraco` (not wildcard `*, LlmsTxt.Umbraco`) to prevent future internal types in other namespaces auto-registering as TagHelpers.

### Migration

See [`docs/getting-started.md` § Upgrading from v0.6 to v0.7](docs/getting-started.md#upgrading-from-v06-to-v07) for adopter actions. Single-route adopters (only consuming `/llms.txt`, `/llms-full.txt`, or `.md` URLs without subclassing or implementing the package interfaces) need no code changes.

## [v0.6] — Zero-config defaults + onboarding hint

(Earlier history: see `git log` and per-commit messages.)
