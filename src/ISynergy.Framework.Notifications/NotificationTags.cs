namespace ISynergy.Framework.Notifications;

/// <summary>
/// The names under which the systems know a notification. The server sends them, and the application uses them to remove the
/// notification from the list of the system.
/// </summary>
public static class NotificationTags
{
    /// <summary>The channel on Android, and the name of its small picture.</summary>
    public const string AndroidChannel = "isynergy_notifications";

    /// <summary>The field with the identifier of the notification, in the data that Apple and Google pass on.</summary>
    public const string IdentifierField = "notificationId";

    private const int LongestWindowsTag = 16;

    /// <summary>Gets the name for Google and Apple.</summary>
    /// <param name="notificationId">The notification.</param>
    /// <returns>The name.</returns>
    public static string For(Guid notificationId) => notificationId.ToString("N");

    /// <summary>Gets the name for Windows, which allows 16 characters.</summary>
    /// <param name="notificationId">The notification.</param>
    /// <returns>The name.</returns>
    public static string ForWindows(Guid notificationId) => For(notificationId)[..LongestWindowsTag];
}
