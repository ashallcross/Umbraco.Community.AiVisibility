using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Infrastructure.Scoping;
using Umbraco.Community.AiVisibility.Persistence.Entities;
using Umbraco.Community.AiVisibility.Persistence.Migrations;

namespace Umbraco.Community.AiVisibility.Tests.Integration;

/// <summary>
/// Runs the package migration plan against a real database, from the state
/// v1.5 left behind and from an empty one.
/// </summary>
[TestFixture]
public sealed class RequestLogMigrationIntegrationTests : IntegrationTestBase
{
    private const string V15State = "7C2E9A41-5B3D-4E8F-A6C1-0D4B8F2E7A93";

    [Test]
    public async Task UpgradeFromV15_KeepsExistingRows_AndAcceptsNewOnes()
    {
        Execute(db =>
        {
            db.Execute("DROP TABLE IF EXISTS aiVisibilityRequestLog");
            db.Execute(db.DatabaseType.GetProviderName().Contains("sqlite", StringComparison.OrdinalIgnoreCase)
                ? V15TableSqlite
                : V15TableSqlServer);
            db.Execute(
                "INSERT INTO aiVisibilityRequestLog (createdUtc, path, culture, userAgentClass) VALUES (@0, @1, @2, @3)",
                new DateTime(2026, 5, 4), "/old", "en-gb", "AiTraining");
        });

        await RunPlan(V15State);
        Execute(db => db.Insert(NewRow("/new")));

        var rows = Read();
        Assert.That(
            rows.Select(r => (r.Path, r.BotName)),
            Is.EqualTo(new (string, string?)[] { ("/old", null), ("/new", "GPTBot") }));
    }

    [Test]
    public async Task FreshInstall_RunsTheWholePlan()
    {
        Execute(db => db.Execute("DROP TABLE IF EXISTS aiVisibilityRequestLog"));

        await RunPlan(string.Empty);
        Execute(db => db.Insert(NewRow("/new")));

        Assert.That(Read().Single().BotName, Is.EqualTo("GPTBot"));
    }

    private static RequestLogEntry NewRow(string path) => new()
    {
        CreatedUtc = new DateTime(2026, 5, 5),
        Path = path,
        Culture = "en-gb",
        UserAgentClass = "AiTraining",
        BotName = "GPTBot",
    };

    private async Task RunPlan(string fromState)
    {
        var result = await Services.GetRequiredService<IMigrationPlanExecutor>()
            .ExecutePlanAsync(new AiVisibilityPackageMigrationPlan(), fromState);
        Assert.That(result.Successful, Is.True, result.Exception?.ToString());
    }

    private List<RequestLogEntry> Read()
    {
        var rows = new List<RequestLogEntry>();
        Execute(db => rows = db.Fetch<RequestLogEntry>("ORDER BY id"));
        return rows;
    }

    private void Execute(Action<global::Umbraco.Cms.Infrastructure.Persistence.IUmbracoDatabase> action)
    {
        using var scope = Services.GetRequiredService<IScopeProvider>().CreateScope();
        action(scope.Database);
        scope.Complete();
    }

    private const string V15TableSqlite = """
        CREATE TABLE aiVisibilityRequestLog (
            id INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,
            createdUtc TEXT NOT NULL,
            path TEXT NOT NULL,
            contentKey TEXT NULL,
            culture TEXT NOT NULL,
            userAgentClass TEXT NOT NULL,
            referrerHost TEXT NULL)
        """;

    private const string V15TableSqlServer = """
        CREATE TABLE aiVisibilityRequestLog (
            id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_aiVisibilityRequestLog PRIMARY KEY,
            createdUtc DATETIME NOT NULL,
            path NVARCHAR(2048) NOT NULL,
            contentKey UNIQUEIDENTIFIER NULL,
            culture NVARCHAR(16) NOT NULL,
            userAgentClass NVARCHAR(64) NOT NULL,
            referrerHost NVARCHAR(256) NULL)
        """;
}
