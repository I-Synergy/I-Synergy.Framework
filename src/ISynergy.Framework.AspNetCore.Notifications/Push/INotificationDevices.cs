using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// The installations that receive notifications while the application is closed.
/// </summary>
internal interface INotificationDevices
{
    /// <summary>Tells which push services reach an application.</summary>
    /// <param name="application">The code of the application.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<NotificationPushSettings> GetSettingsAsync(string? application, CancellationToken cancellationToken);

    /// <summary>Adds an installation or renews it.</summary>
    /// <param name="application">The code of the application.</param>
    /// <param name="registration">What the application sent.</param>
    /// <param name="userId">The signed-in user.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><see langword="false"/> when the registration is not valid.</returns>
    Task<bool> RegisterAsync(string? application, NotificationDeviceRegistration registration, Guid? userId, CancellationToken cancellationToken);
}
