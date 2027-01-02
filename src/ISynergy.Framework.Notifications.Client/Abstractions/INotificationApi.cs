using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.Notifications.Client.Abstractions;

/// <summary>
/// The requests to the notification server.
/// </summary>
internal interface INotificationApi
{
    /// <summary>Gets the list for everyone and for this application.</summary>
    Task<NotificationList> GetPublicAsync(CancellationToken cancellationToken);

    /// <summary>Gets the list of the signed-in user.</summary>
    Task<PersonalNotificationList> GetPersonalAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>Confirms a notification, by name when there is an access token.</summary>
    Task ConfirmAsync(Guid notificationId, string? accessToken, CancellationToken cancellationToken);

    /// <summary>Gets what the server can send to a closed application.</summary>
    Task<NotificationPushSettings> GetPushSettingsAsync(CancellationToken cancellationToken);

    /// <summary>Registers this installation, for the signed-in user when there is an access token.</summary>
    Task RegisterAsync(NotificationDeviceRegistration registration, string? accessToken, CancellationToken cancellationToken);
}
