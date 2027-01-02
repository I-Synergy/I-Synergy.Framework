using Android.App;
using Firebase.Messaging;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// Receives what Firebase delivers while the application is open. While it is closed, Firebase shows the notification itself.
/// </summary>
[Service(Exported = false)]
[IntentFilter(["com.google.firebase.MESSAGING_EVENT"])]
internal sealed class NotificationMessagingService : FirebaseMessagingService
{
    /// <inheritdoc />
    public override void OnNewToken(string token) => CurrentNotifications.Service?.Refresh();

    /// <inheritdoc />
    public override void OnMessageReceived(RemoteMessage message) => CurrentNotifications.Service?.Refresh();
}
