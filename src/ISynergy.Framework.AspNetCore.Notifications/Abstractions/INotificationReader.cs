using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Abstractions;

/// <summary>
/// Answers the applications.
/// </summary>
internal interface INotificationReader
{
    /// <summary>Gets the open notifications for everyone and for an application.</summary>
    Task<NotificationList> GetPublicAsync(string? application, CancellationToken cancellationToken);

    /// <summary>Gets what only the user may know.</summary>
    Task<PersonalNotificationList> GetPersonalAsync(Guid userId, string? application, CancellationToken cancellationToken);

    /// <summary>Confirms a notification, for a user or anonymously.</summary>
    /// <returns><see langword="false"/> when there is no such notification for this caller.</returns>
    Task<bool> ConfirmAsync(Guid notificationId, Guid? userId, CancellationToken cancellationToken);
}
