using ISynergy.Framework.Notifications.Client.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// The services of the running application, for the classes that the system creates.
/// </summary>
internal static class CurrentNotifications
{
    /// <summary>Gets the notifications, or <see langword="null"/> while the application starts.</summary>
    public static INotificationService? Service => IPlatformApplication.Current?.Services?.GetService<INotificationService>();

    /// <summary>Gets a value indicating whether the user works in the application now.</summary>
    public static bool IsActive => IPlatformApplication.Current?.Services?.GetService<NotificationWindowObserver>()?.IsActive == true;
}
