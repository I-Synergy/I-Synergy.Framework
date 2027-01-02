using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Maui.Options;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Maui.ApplicationModel;
using Windows.Foundation;
using Windows.Networking.PushNotifications;
using Windows.UI.Notifications;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// The notifications of Windows, through the Windows Push Notification Services. They need the identity of a package (MSIX).
/// </summary>
internal sealed class PlatformSystemNotifications : ISystemNotifications
{
    private PushNotificationChannel? _channel;

    /// <inheritdoc />
    public NotificationPushServices Service =>
        AppInfo.Current.PackagingModel == AppPackagingModel.Packaged ? NotificationPushServices.Windows : NotificationPushServices.None;

    /// <summary>Windows needs nothing at the start.</summary>
    /// <param name="options">The settings.</param>
    public static void Prepare(MauiNotificationOptions options)
    {
        // Android and Apple prepare something here. Windows asks for its channel when the address is needed.
    }

    /// <inheritdoc />
    public async Task<NotificationAddress?> GetAddressAsync(NotificationPushSettings settings, CancellationToken cancellationToken = default)
    {
        // A channel ends after 30 days; Windows returns the one it has as long as that is right.
        var channel = await PushNotificationChannelManager.CreatePushNotificationChannelForApplicationAsync().AsTask(cancellationToken).ConfigureAwait(false);

        if (_channel is not null)
            _channel.PushNotificationReceived -= OnReceived;

        channel.PushNotificationReceived += OnReceived;
        _channel = channel;
        return new NotificationAddress(NotificationPushServices.Windows, channel.Uri);
    }

    /// <inheritdoc />
    public Task RemoveAsync(Guid notificationId, CancellationToken cancellationToken = default)
    {
        ToastNotificationManager.History.Remove(NotificationTags.ForWindows(notificationId));
        return Task.CompletedTask;
    }

    /// <summary>The user works in the application: it shows the notification itself, as a pop-up.</summary>
    private static void OnReceived(PushNotificationChannel sender, PushNotificationReceivedEventArgs args)
    {
        CurrentNotifications.Service?.Refresh();

        if (args.NotificationType == PushNotificationType.Toast && CurrentNotifications.IsActive)
            args.Cancel = true;
    }
}
