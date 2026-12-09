# Dependency status

When you `dotnet add package Umbraco.Community.AiVisibility` and build, you may see vulnerability and obsolete-API warnings. This doc explains what they are, why we ship with them, and when we expect them to be resolved.

## Extraction dependencies

The Markdown pipeline depends on these packages directly (as of v1.5.0). They flow to your site as package dependencies, so an adopter `IMarkdownContentExtractor` or `IContentRegionSelector` that uses them compiles against these versions or newer:

| Package | Version | Used for |
|---|---|---|
| `ReverseMarkdown` | 6.3.0 | HTML → Markdown conversion |
| `AngleSharp` | 1.5.2 | HTML parsing and region selection (ReverseMarkdown 6.3.0 requires 1.5.2 or newer) |
| `SmartReader` | 0.11.0 | Readability-style fallback when no content region matches |

## Vulnerability warnings (NU1902 / NU1903)

As of v1.5.0 the package declares the Umbraco dependency range `[17.3.2, 19.0.0)` and is compiled against Umbraco 17.3.2, so it installs on any 17.x site from 17.3.2 and on any 18.x site. The `< 19.0.0` cap is there because Umbraco 19 is due to remove an API the package uses (see [Obsolete API warnings](#obsolete-api-warnings-cs0618)). Version 1.4.0 supports Umbraco 17 only, and so do 1.3.0 and earlier, although they declare no upper bound.

Restoring against the 17.3.2 floor reports the advisories below. All come from packages that Umbraco itself pulls in transitively, not from the package's own direct dependencies (ReverseMarkdown, AngleSharp, SmartReader). **They are suppressed in the package's own build only**, one `NuGetAuditSuppress` entry per advisory in [`AiVisibility.AuditSuppressions.props`](../AiVisibility.AuditSuppressions.props); nothing is suppressed in your site. Your site resolves Umbraco's dependency tree at the Umbraco version you install, and Umbraco 17.8.2 or later carries patched versions, so on a current 17.x site your restore does not report them.

| Severity | Code | Package + version (at Umbraco 17.3.2) | Advisories | Status |
|---|---|---|---|---|
| Moderate | NU1902 | `MailKit` 4.15.1 | [GHSA-9j88-vvj5-vhgr](https://github.com/advisories/GHSA-9j88-vvj5-vhgr) | Pulled in by Umbraco's email infrastructure. Fixed in Umbraco 17.8.2's graph. |
| High + moderate | NU1903 / NU1902 | `MessagePack` 3.1.4 | 13 advisories, e.g. [GHSA-382j-8mxh-c7x2](https://github.com/advisories/GHSA-382j-8mxh-c7x2), [GHSA-2f33-pr97-265q](https://github.com/advisories/GHSA-2f33-pr97-265q) | Pulled in by Umbraco's dependency tree. Fixed in Umbraco 17.8.2's graph. |
| High + moderate | NU1903 / NU1902 | `System.Security.Cryptography.Pkcs` 10.0.0 | [GHSA-846f-f764-76mx](https://github.com/advisories/GHSA-846f-f764-76mx), [GHSA-2fmv-rv2c-59x7](https://github.com/advisories/GHSA-2fmv-rv2c-59x7) | Pulled in by Umbraco's dependency tree. Fixed in Umbraco 17.8.2's graph. |
| High | NU1903 | `System.Security.Cryptography.Xml` 8.0.0 | 12 advisories, e.g. [GHSA-37gx-xxp4-5rgx](https://github.com/advisories/GHSA-37gx-xxp4-5rgx), [GHSA-w3x6-4m5h-cxqf](https://github.com/advisories/GHSA-w3x6-4m5h-cxqf) | Pulled in by Umbraco's security infrastructure. Fixed in Umbraco 17.8.2's graph. |
| High | NU1903 | `Microsoft.OpenApi` 2.4.1 | [GHSA-v5pm-xwqc-g5wc](https://github.com/advisories/GHSA-v5pm-xwqc-g5wc) | Pulled in by Umbraco's dependency tree. Fixed in Umbraco 17.8.2's graph. |

The suppression file also lists `MimeKit` ([GHSA-g7hc-96xr-gvvx](https://github.com/advisories/GHSA-g7hc-96xr-gvvx)) and `Microsoft.Build.Tasks.Core` ([GHSA-h4j7-5rxr-p4wc](https://github.com/advisories/GHSA-h4j7-5rxr-p4wc)). These come from the shared Core project's Umbraco 13 build target, which is not part of the v17 package.

### What you can do

- **Run a current Umbraco 17.x patch.** It is the host site's Umbraco version, not the package's floor, that decides which versions of these packages your site uses. Umbraco 17.8.2 or later clears all of the above.
- **If your site is pinned below 17.8.2** and your security policy requires zero NU1903 warnings, upgrade Umbraco rather than suppressing the warnings; they are surfacing real advisories in the underlying libraries. If you must suppress, use `NuGetAuditSuppress` per advisory rather than a blanket `<NoWarn>NU1902;NU1903</NoWarn>`, so a new advisory still shows.
- **Each release is checked for any NEW NU1902 / NU1903 beyond these.** Releases are cut manually (the package has no CI pipeline), so this is a manual pre-ship check: the suppression list is re-derived from a fresh restore and only the advisories listed above are suppressed.

## Obsolete API warnings (CS0618)

A Release build of the package gives one `CS0618` warning (as of v1.5.0), for an Umbraco API scheduled for removal in Umbraco 19. It still works on 17.x and 18.x. The APIs that Umbraco 18 removed were all replaced in v1.5.0.

### Sites slated for v19 migration

| Obsolete API | Where it's used in the package | Replacement we'll move to |
|---|---|---|
| `IContentService.GetPagedChildren(int, long, int, out long, IQuery<IContent>?, Ordering?)` | `Backoffice/SettingsManagementApiController.cs` | The all-parameters overload |

### What you can do

- **Nothing.** The warning comes from the package's own build and is harmless on 17.x and 18.x.
- **If you fork the package**, the table above shows the call site. PRs welcome.
