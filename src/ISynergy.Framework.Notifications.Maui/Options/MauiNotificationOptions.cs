using ISynergy.Framework.Notifications.Client.Options;

namespace ISynergy.Framework.Notifications.Maui.Options;

/// <summary>
/// What a .NET MAUI application sets to receive notifications.
/// </summary>
public sealed class MauiNotificationOptions : NotificationClientOptions
{
    /// <summary>
    /// Gets the values of the Firebase project, which Android needs for notifications while the application is closed.
    /// Without them such notifications do not arrive on Android.
    /// </summary>
    public FirebaseClientOptions Firebase { get; } = new();
}
