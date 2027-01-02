using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Sends through one push service.
/// </summary>
internal interface INotificationPushChannel
{
    /// <summary>Gets the service.</summary>
    NotificationPushServices Service { get; }

    /// <summary>Determines whether the settings for an application are there.</summary>
    /// <param name="application">The code of the application.</param>
    bool CanReach(string application);

    /// <summary>
    /// Determines whether an address can come from this service. Anyone can register an address, so this also keeps the
    /// server from calling a place it should not.
    /// </summary>
    /// <param name="address">The address.</param>
    bool IsValid(NotificationAddress address);

    /// <summary>Sends a notification to one device.</summary>
    /// <param name="device">The device.</param>
    /// <param name="content">What it shows.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<PushResults> SendAsync(NotificationDevice device, PushContent content, CancellationToken cancellationToken);
}
