using Foundation;
using UserNotifications;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// Decides what the system does with a notification that arrives or is tapped.
/// </summary>
internal sealed class NotificationCenterDelegate : UNUserNotificationCenterDelegate
{
    /// <summary>The application is open: it shows the notification itself, as a pop-up.</summary>
    public override void WillPresentNotification(UNUserNotificationCenter center, UNNotification notification, Action<UNNotificationPresentationOptions> completionHandler)
    {
        if (!IsFromServer(notification))
        {
            completionHandler(UNNotificationPresentationOptions.Banner | UNNotificationPresentationOptions.List | UNNotificationPresentationOptions.Sound);
            return;
        }

        CurrentNotifications.Service?.Refresh();
        completionHandler(UNNotificationPresentationOptions.None);
    }

    /// <summary>The user tapped the notification, which counts as opening the application.</summary>
    public override void DidReceiveNotificationResponse(UNUserNotificationCenter center, UNNotificationResponse response, Action completionHandler)
    {
        if (IsFromServer(response.Notification))
            CurrentNotifications.Service?.Reopened();

        completionHandler();
    }

    private static bool IsFromServer(UNNotification notification) =>
        notification.Request.Content.UserInfo.ContainsKey(new NSString(NotificationTags.IdentifierField));
}
