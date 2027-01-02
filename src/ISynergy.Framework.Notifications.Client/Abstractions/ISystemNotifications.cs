using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.Notifications.Client.Abstractions;

/// <summary>
/// The notifications of the operating system or the browser, which reach the user while the application is closed.
/// </summary>
public interface ISystemNotifications
{
    /// <summary>Gets the push service of this platform, or <see cref="NotificationPushServices.None"/> when it has none.</summary>
    NotificationPushServices Service { get; }

    /// <summary>
    /// Gets where this installation is reached. It is called only when the server can use <see cref="Service"/>, and asks the
    /// user for permission when that is needed and was not asked before.
    /// </summary>
    /// <param name="settings">What the server can send.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The address, or <see langword="null"/> without permission.</returns>
    Task<NotificationAddress?> GetAddressAsync(NotificationPushSettings settings, CancellationToken cancellationToken = default);

    /// <summary>Removes a notification from the list of the system, because the application shows it now.</summary>
    /// <param name="notificationId">The notification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when it is removed.</returns>
    Task RemoveAsync(Guid notificationId, CancellationToken cancellationToken = default);
}
