using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Infrastructure.Scoping;
using Umbraco.Community.AiVisibility.Persistence;
using Umbraco.Community.AiVisibility.Persistence.Entities;
using Umbraco.Community.AiVisibility.Persistence.Migrations;

namespace Umbraco.Community.AiVisibility.Tests.Integration;

/// <summary>
/// Runs the dashboard's report queries against a real database: the grouping
/// and paging SQL can't be checked with a substituted reader.
/// </summary>
[TestFixture]
public sealed class AnalyticsReaderIntegrationTests : IntegrationTestBase
{
    private static readonly DateTime Day = new(2026, 5, 4, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid About = Guid.NewGuid();
    private static readonly string[] NoClasses = [];

    private DefaultAnalyticsReader _reader = null!;

    [SetUp]
    public async Task SeedRequestLog()
    {
        var scopeProvider = Services.GetRequiredService<IScopeProvider>();
        using (var scope = scopeProvider.CreateScope())
        {
            scope.Database.Execute("DROP TABLE IF EXISTS aiVisibilityRequestLog");
            scope.Complete();
        }

        var result = await Services.GetRequiredService<IMigrationPlanExecutor>()
            .ExecutePlanAsync(new AiVisibilityPackageMigrationPlan(), string.Empty);
        Assert.That(result.Successful, Is.True, result.Exception?.ToString());

        using (var scope = scopeProvider.CreateScope())
        {
            Insert("/about", About, "en-gb", "AiTraining", "GPTBot", minute: 1);
            Insert("/about/", About, "en-gb", "AiSearchRetrieval", "OAI-SearchBot", minute: 2);
            Insert("/about", About, "en-gb", "AiTraining", "GPTBot", minute: 3);
            Insert("/a-propos", About, "fr-fr", "AiTraining", "GPTBot", minute: 4);
            Insert("/llms.txt", null, "en-gb", "AiTraining", "GPTBot", minute: 5);
            Insert("/llms-full.txt", null, "en-gb", "HumanBrowser", null, minute: 6);
            Insert("/about", About, "en-gb", "AiTraining", "GPTBot", minute: 60 * 24);
            scope.Complete();

            void Insert(string path, Guid? key, string culture, string uaClass, string? bot, int minute)
                => scope.Database.Insert(new RequestLogEntry
                {
                    CreatedUtc = Day.AddMinutes(minute),
                    Path = path,
                    ContentKey = key,
                    Culture = culture,
                    UserAgentClass = uaClass,
                    BotName = bot,
                });
        }

        _reader = new DefaultAnalyticsReader(scopeProvider);
    }

    [Test]
    public void ReadTopPages_GroupsByPageAndCulture_AndKeepsManifestsApart()
    {
        var rows = _reader.ReadTopPages(Day, Day.AddDays(1), NoClasses, botName: null, take: 10);

        Assert.That(
            rows.Select(r => (r.Path, r.ContentKey, r.Culture, r.Hits)),
            Is.EquivalentTo(new (string, Guid?, string, long)[]
            {
                ("/about", About, "en-gb", 3),
                ("/a-propos", About, "fr-fr", 1),
                ("/llms-full.txt", null, "en-gb", 1),
                ("/llms.txt", null, "en-gb", 1),
            }));
        Assert.That((rows[0].Path, rows[0].LastSeenUtc), Is.EqualTo(("/about", Day.AddMinutes(3))));
    }

    [Test]
    public void ReadTopPages_AppliesClassBotAndTake()
    {
        var training = _reader.ReadTopPages(Day, Day.AddDays(1), ["AiTraining"], "GPTBot", take: 1);
        var search = _reader.ReadTopPages(Day, Day.AddDays(1), NoClasses, "OAI-SearchBot", take: 10);

        Assert.Multiple(() =>
        {
            Assert.That(training.Select(r => (r.Path, r.Hits)), Is.EqualTo(new[] { ("/about", 2L) }));
            Assert.That(search.Select(r => (r.Path, r.Hits)), Is.EqualTo(new[] { ("/about/", 1L) }));
        });
    }

    [Test]
    public void ReadBots_CountsNamedRequestsOnly()
    {
        var rows = _reader.ReadBots(Day, Day.AddDays(1), NoClasses, take: 10);

        Assert.That(
            rows.Select(r => (r.BotName, r.UserAgentClass, r.Hits)),
            Is.EqualTo(new[] { ("GPTBot", "AiTraining", 4L), ("OAI-SearchBot", "AiSearchRetrieval", 1L) }));
    }
}
