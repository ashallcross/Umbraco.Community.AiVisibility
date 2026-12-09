using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace Umbraco.Community.AiVisibility.Persistence.Migrations;

/// <summary>
/// Saves a content type from a migration and interprets the returned status.
/// </summary>
internal static class ContentTypeSaver
{
    /// <param name="save">The content type service's create or update call.</param>
    /// <param name="contentType">The content type to save.</param>
    /// <param name="logger">The calling migration's logger.</param>
    /// <returns>
    /// <c>true</c> when saved; <c>false</c> when one of the site's notification
    /// handlers cancelled the save, which must not fail the migration.
    /// </returns>
    /// <exception cref="InvalidOperationException">The save failed for any other reason.</exception>
    public static async Task<bool> SaveAsync(
        Func<IContentType, Guid, Task<Attempt<ContentTypeOperationStatus>>> save,
        IContentType contentType,
        ILogger logger)
    {
        var attempt = await save(contentType, global::Umbraco.Cms.Core.Constants.Security.SuperUserKey);
        switch (attempt.Result)
        {
            case ContentTypeOperationStatus.Success:
                return true;
            case ContentTypeOperationStatus.CancelledByNotification:
                logger.LogWarning(
                    "AiVisibility: saving content type {Alias} was cancelled by a notification handler; continuing without the change, and this migration step will not run again",
                    contentType.Alias);
                return false;
            default:
                throw new InvalidOperationException(
                    $"AiVisibility: saving content type '{contentType.Alias}' failed with status {attempt.Result}");
        }
    }
}
