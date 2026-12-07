using Umbraco.Cms.Core.Models.PublishedContent;

namespace Umbraco.Community.AiVisibility;

/// <summary>
/// Reads the <see cref="IPublishedContent"/> properties that Umbraco 18 moved to
/// <see cref="IPublishedElement"/>. A direct call compiled against Umbraco 17
/// throws <see cref="MissingMethodException"/> on 18, so each getter is looked up
/// once at runtime and cached as a delegate.
/// </summary>
internal static class PublishedCompat
{
    private static readonly Func<IPublishedContent, string?> NameGetter =
        CreateGetter<string?>("Name");

    private static readonly Func<IPublishedContent, DateTime> UpdateDateGetter =
        CreateGetter<DateTime>("UpdateDate");

    private static readonly Func<IPublishedContent, IReadOnlyDictionary<string, PublishedCultureInfo>> CulturesGetter =
        CreateGetter<IReadOnlyDictionary<string, PublishedCultureInfo>>("Cultures");

    public static string? Name(IPublishedContent content) => NameGetter(content);

    public static DateTime UpdateDate(IPublishedContent content) => UpdateDateGetter(content);

    public static IReadOnlyDictionary<string, PublishedCultureInfo> Cultures(IPublishedContent content)
        => CulturesGetter(content);

    private static Func<IPublishedContent, T> CreateGetter<T>(string propertyName)
    {
        // GetProperty on an interface does not search its base interfaces.
        var property = typeof(IPublishedContent).GetInterfaces()
            .Prepend(typeof(IPublishedContent))
            .Select(type => type.GetProperty(propertyName))
            .FirstOrDefault(candidate => candidate is not null)
            ?? throw new MissingMemberException(nameof(IPublishedContent), propertyName);

        return property.GetMethod!.CreateDelegate<Func<IPublishedContent, T>>();
    }
}
