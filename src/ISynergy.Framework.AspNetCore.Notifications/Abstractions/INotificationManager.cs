using ISynergy.Framework.AspNetCore.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Abstractions;

/// <summary>
/// Sends, withdraws and follows notifications. It does not check who calls it: the caller has authorized the administrator.
/// </summary>
public interface INotificationManager
{
    /// <summary>Gets the newest notifications with their state.</summary>
    /// <param name="count">The largest number of notifications.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The notifications, newest first.</returns>
    Task<IReadOnlyList<NotificationOverview>> GetNotificationsAsync(int count = 100, CancellationToken cancellationToken = default);

    /// <summary>Gets the receiver of a notification for one user, or the signed-in users who confirmed one for more people.</summary>
    /// <param name="notificationId">The notification.</param>
    /// <param name="count">The largest number of users.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The users, last confirmed first.</returns>
    Task<IReadOnlyList<NotificationConfirmation>> GetConfirmationsAsync(Guid notificationId, int count = 200, CancellationToken cancellationToken = default);

    /// <summary>Gets the applications that can receive notifications.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The applications.</returns>
    Task<IReadOnlyList<NotificationApplication>> GetApplicationsAsync(CancellationToken cancellationToken = default);

    /// <summary>Finds one user by exactly what an administrator typed.</summary>
    /// <param name="search">The text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The user, or <see langword="null"/> when there is none.</returns>
    Task<NotificationUser?> FindUserAsync(string search, CancellationToken cancellationToken = default);

    /// <summary>Checks a draft without sending it.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>What has to be corrected; empty when it can be sent.</returns>
    Task<IReadOnlyList<Enumerations.NotificationErrors>> ValidateAsync(NotificationDraft draft, CancellationToken cancellationToken = default);

    /// <summary>Stores a draft and tells the connected applications, unless something has to be corrected first.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="administrator">Who sends it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The identifier, or what has to be corrected.</returns>
    Task<NotificationSendResult> SendAsync(NotificationDraft draft, NotificationAdministrator administrator, CancellationToken cancellationToken = default);

    /// <summary>Withdraws a notification. Applications that have not shown it yet no longer do.</summary>
    /// <param name="notificationId">The notification.</param>
    /// <param name="administrator">Who withdraws it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><see langword="false"/> when it does not exist or was withdrawn before.</returns>
    Task<bool> WithdrawAsync(Guid notificationId, NotificationAdministrator administrator, CancellationToken cancellationToken = default);
}
