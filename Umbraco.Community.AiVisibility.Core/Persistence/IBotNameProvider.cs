namespace Umbraco.Community.AiVisibility.Persistence;

/// <summary>
/// Optional companion to <see cref="IUserAgentClassifier"/>: names the crawler
/// or AI tool behind a request. Implement it on the same class as the
/// classifier. A classifier that doesn't implement it keeps working, and its
/// requests are logged without a name.
/// </summary>
public interface IBotNameProvider
{
    /// <summary>
    /// Returns the name of the known crawler or AI tool in the supplied
    /// User-Agent string (e.g. <c>GPTBot</c>), or <c>null</c> when there is
    /// none. Implementations must return a fixed token, never the raw header:
    /// the value is stored in the request log.
    /// </summary>
    string? IdentifyBot(string? userAgent);
}
