using Microsoft.Extensions.Logging;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Community.AiVisibility.Persistence.Entities;

namespace Umbraco.Community.AiVisibility.Persistence.Migrations;

/// <summary>
/// Adds the nullable <c>botName</c> column to <c>aiVisibilityRequestLog</c>.
/// Existing rows keep <c>NULL</c>: the User-Agent they came from was never
/// stored, so the name can't be filled in afterwards.
/// </summary>
/// <remarks>
/// A no-op on fresh installs, where the table is created from
/// <see cref="RequestLogEntry"/> and already has the column.
/// </remarks>
public sealed class AddBotNameColumn_1_6 : AsyncMigrationBase
{
    internal const string TableName = "aiVisibilityRequestLog";
    internal const string ColumnName = "botName";

    private readonly ILogger<AddBotNameColumn_1_6> _logger;

    public AddBotNameColumn_1_6(IMigrationContext context, ILogger<AddBotNameColumn_1_6> logger)
        : base(context)
        => _logger = logger;

    protected override Task MigrateAsync()
    {
        if (ColumnExists(TableName, ColumnName))
        {
            _logger.LogDebug(
                "AiVisibility: column {ColumnName} already exists on {TableName}; nothing to add.",
                ColumnName,
                TableName);
            return Task.CompletedTask;
        }

        AddColumn<RequestLogEntry>(TableName, ColumnName);
        _logger.LogInformation(
            "AiVisibility: added column {ColumnName} to {TableName}.",
            ColumnName,
            TableName);
        return Task.CompletedTask;
    }
}
