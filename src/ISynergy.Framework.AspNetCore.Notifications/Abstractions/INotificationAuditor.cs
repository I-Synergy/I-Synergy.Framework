using ISynergy.Framework.AspNetCore.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Abstractions;

/// <summary>
/// Records in the audit trail of the application that a notification was sent or withdrawn. Optional.
/// </summary>
public interface INotificationAuditor
{
    /// <summary>
    /// Called before the change is saved, in the same scope. An implementation that adds its row to the same database
    /// context gets it saved together with the change, so neither exists without the other. An exception stops the change.
    /// </summary>
    /// <param name="change">What the administrator did.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the change is recorded.</returns>
    Task RecordAsync(NotificationChange change, CancellationToken cancellationToken = default);
}
