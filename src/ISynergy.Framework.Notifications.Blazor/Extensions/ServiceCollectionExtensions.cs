using ISynergy.Framework.Notifications.Blazor.Services;
using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Extensions;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ISynergy.Framework.Notifications.Blazor.Extensions;

/// <summary>
/// Registers receiving notifications in a Blazor WebAssembly application.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Receives notifications and shows them as a pop-up. Place <c>&lt;NotificationHost /&gt;</c> once in the layout; it
    /// starts receiving.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the server, the code of the application and, with accounts, the access token.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddWebNotifications(this IServiceCollection services, Action<NotificationClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new NotificationClientOptions { Platform = NotificationPlatforms.Web };
        configure(options);

        // Scoped, because the script runtime is.
        services.TryAddScoped<NotificationScript>();
        services.TryAddScoped<BrowserSystemNotifications>();
        services.TryAddScoped<ISystemNotifications>(provider => provider.GetRequiredService<BrowserSystemNotifications>());

        return services.AddNotificationClient<BrowserNotificationPresenter, BrowserNotificationStore>(options, ServiceLifetime.Scoped);
    }
}
