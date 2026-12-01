using Microsoft.Extensions.Logging;

namespace Umbraco.Community.AiVisibility.Robots;

/// <summary>
/// Parses the explicit host list from <c>AiVisibility:RobotsAuditor:Hosts</c>. Shared by the Health Check
/// view, the recurring <c>RobotsAuditRefreshJob</c> and the startup audit so all three audit the same hosts.
/// </summary>
internal static class RobotsAuditHostList
{
    /// <summary>
    /// Returns <c>true</c> when at least one non-blank entry is configured ("pinned" mode): the caller must then
    /// audit exactly <paramref name="hosts"/> and skip IDomain / request-host discovery. <paramref name="hosts"/>
    /// can be empty in pinned mode when every entry was invalid — the caller still must not fall back to
    /// discovery, so a typo never causes hosts the operator tried to avoid to be audited. Returns <c>false</c>
    /// when nothing is configured, meaning "discover as before".
    /// </summary>
    /// <remarks>
    /// Entries are absolute <c>http(s)</c> URLs (<c>https://www.example.com</c>) or bare hosts
    /// (<c>www.example.com</c>, treated as <c>https</c>). Only the host and scheme are used; a port, path or
    /// query is ignored, as for IDomain bindings. Hosts are de-duplicated case-insensitively, first scheme wins.
    /// </remarks>
    public static bool TryResolve(
        IEnumerable<string>? configured,
        ILogger logger,
        out IReadOnlyList<(string Host, string Scheme)> hosts)
    {
        var entries = (configured ?? Array.Empty<string>())
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .ToArray();

        if (entries.Length == 0)
        {
            hosts = Array.Empty<(string Host, string Scheme)>();
            return false;
        }

        var resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (!TryParse(entry, out var host, out var scheme))
            {
                logger.LogWarning(
                    "Robots audit: ignoring AiVisibility:RobotsAuditor:Hosts entry {Entry} — expected a host name or an http(s) URL",
                    entry);
                continue;
            }

            resolved.TryAdd(host, scheme);
        }

        hosts = resolved.Select(kv => (kv.Key, kv.Value)).ToArray();
        return true;
    }

    private static bool TryParse(string entry, out string host, out string scheme)
    {
        host = string.Empty;
        scheme = string.Empty;

        // A scheme-qualified entry ("https://x", "ftp://x") must be http(s) as written; only an entry without a
        // scheme is treated as a bare host under https. ("x:8080" can parse as a custom scheme, so the presence
        // of "://" — not a successful absolute parse — decides which form it is.)
        Uri? uri;
        if (entry.Contains("://", StringComparison.Ordinal))
        {
            if (!Uri.TryCreate(entry, UriKind.Absolute, out uri) || !IsHttp(uri))
            {
                return false;
            }
        }
        else if (!Uri.TryCreate($"https://{entry}", UriKind.Absolute, out uri))
        {
            return false;
        }

        if (string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }

        host = uri.Host;
        scheme = uri.Scheme;
        return true;
    }

    private static bool IsHttp(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp;
}
