using ISynergy.Framework.Notifications.Client.Extensions;
using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Maui.Options;
using ISynergy.Framework.Notifications.Maui.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Storage;

namespace ISynergy.Framework.Notifications.Maui.Extensions;

/// <summary>
/// Registers receiving notifications in a .NET MAUI application.
/// </summary>
public static class MauiAppBuilderExtensions
{
    private const string MappingKey = "ISynergy.Framework.Notifications";

    /// <summary>
    /// Receives notifications and shows them as a pop-up over the application. It starts with the first window, and the
    /// version and the platform are known. While the application is closed the system shows them, when the server can send
    /// to this platform; see the readme for the few things Android and Apple need for that.
    /// </summary>
    /// <param name="builder">The application builder.</param>
    /// <param name="configure">Sets the server, the code of the application, the store page and, with accounts, the access token.</param>
    /// <returns>The application builder.</returns>
    public static MauiAppBuilder UseNotifications(this MauiAppBuilder builder, Action<MauiNotificationOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new MauiNotificationOptions
        {
            Platform = GetPlatform(),
            Version = AppInfo.Current.VersionString
        };
        configure(options);

        builder.Services.TryAddSingleton(Preferences.Default);
        builder.Services.TryAddSingleton(Launcher.Default);
        builder.Services.AddNotificationClient<PageNotificationPresenter, PreferencesNotificationStore>(options);
        builder.Services.TryAddSingleton<NotificationWindowObserver>();

        builder.Services.TryAddSingleton(options);

#if ANDROID || IOS || MACCATALYST || WINDOWS
        if (options.SystemNotifications)
        {
            PlatformSystemNotifications.Prepare(options);
            builder.Services.TryAddSingleton<ISystemNotifications, PlatformSystemNotifications>();
        }
#endif

        WindowHandler.Mapper.AppendToMapping(MappingKey, static (handler, view) =>
        {
            if (view is Window window)
                handler.MauiContext?.Services.GetService<NotificationWindowObserver>()?.Observe(window);
        });

        return builder;
    }

    private static NotificationPlatforms GetPlatform()
    {
        var platform = DeviceInfo.Current.Platform;

        if (platform == DevicePlatform.Android)
            return NotificationPlatforms.Android;

        if (platform == DevicePlatform.iOS)
            return NotificationPlatforms.iOS;

        if (platform == DevicePlatform.MacCatalyst)
            return NotificationPlatforms.MacCatalyst;

        return platform == DevicePlatform.WinUI ? NotificationPlatforms.Windows : NotificationPlatforms.None;
    }
}
