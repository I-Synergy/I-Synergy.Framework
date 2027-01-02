namespace ISynergy.Framework.Notifications.Enumerations;

/// <summary>
/// The service that brings a notification to a device while the application is closed.
/// </summary>
/// <remarks>Values are explicit because they are stored and sent; never renumber them.</remarks>
public enum NotificationPushServices
{
    /// <summary>No service.</summary>
    None = 0,

    /// <summary>Firebase Cloud Messaging, for Android.</summary>
    Google = 1,

    /// <summary>Apple Push Notification service, for iPhone, iPad and Mac.</summary>
    Apple = 2,

    /// <summary>Windows Push Notification Services.</summary>
    Windows = 3,

    /// <summary>Web Push, for a browser.</summary>
    Web = 4
}
