using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Maui.Options;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;
using UIKit;
using UserNotifications;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// The notifications of iOS and macOS, through the Apple Push Notification service.
/// </summary>
internal sealed class PlatformSystemNotifications(ILogger<PlatformSystemNotifications> logger) : ISystemNotifications
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>The system does not keep the delegate alive.</summary>
    private static NotificationCenterDelegate? _delegate;

    /// <inheritdoc />
    public NotificationPushServices Service => NotificationPushServices.Apple;

    /// <summary>Follows the notifications. The system wants this before the application finished starting.</summary>
    /// <param name="options">The settings.</param>
    public static void Prepare(MauiNotificationOptions options)
    {
        // An application that handles its own notifications keeps doing so.
        if (UNUserNotificationCenter.Current.Delegate is null)
            UNUserNotificationCenter.Current.Delegate = _delegate ??= new NotificationCenterDelegate();
    }

    /// <inheritdoc />
    public Task<NotificationAddress?> GetAddressAsync(NotificationPushSettings settings, CancellationToken cancellationToken = default) =>
        MainThread.InvokeOnMainThreadAsync(() => GetAddressOnMainThreadAsync(cancellationToken));

    /// <inheritdoc />
    public Task RemoveAsync(Guid notificationId, CancellationToken cancellationToken = default)
    {
        UNUserNotificationCenter.Current.RemoveDeliveredNotifications([NotificationTags.For(notificationId)]);
        return Task.CompletedTask;
    }

    private async Task<NotificationAddress?> GetAddressOnMainThreadAsync(CancellationToken cancellationToken)
    {
        if (UIApplication.SharedApplication.Delegate is not NotificationAppDelegate)
        {
            logger.LogWarning("The AppDelegate of this application does not derive from {Type}, so notifications do not arrive while it is closed", nameof(NotificationAppDelegate));
            return null;
        }

        var center = UNUserNotificationCenter.Current;
        var status = (await center.GetNotificationSettingsAsync()).AuthorizationStatus;

        if (status == UNAuthorizationStatus.NotDetermined)
        {
            await CalmWindow.WaitAsync(cancellationToken);
            await center.RequestAuthorizationAsync(UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound);
            status = (await center.GetNotificationSettingsAsync()).AuthorizationStatus;
        }

        if (status is not (UNAuthorizationStatus.Authorized or UNAuthorizationStatus.Provisional))
            return null;

        var token = await NotificationAppDelegate.RequestTokenAsync().WaitAsync(Patience, cancellationToken);
        return new NotificationAddress(NotificationPushServices.Apple, token);
    }
}
