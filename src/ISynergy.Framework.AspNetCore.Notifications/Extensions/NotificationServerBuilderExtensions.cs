using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.AspNetCore.Notifications.Push;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace ISynergy.Framework.AspNetCore.Notifications.Extensions;

/// <summary>
/// Adds ways to deliver notifications.
/// </summary>
public static class NotificationServerBuilderExtensions
{
    /// <summary>
    /// Also sends notifications to applications that are closed, as notifications of the operating system or the browser. A
    /// push service without its settings is not used, so this can be added before the keys are there.
    /// </summary>
    /// <param name="builder">The notification server.</param>
    /// <param name="configuration">The configuration section that holds <see cref="NotificationPushOptions"/>.</param>
    /// <returns>The notification server.</returns>
    public static INotificationServerBuilder AddPush(this INotificationServerBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return builder.AddPush(options =>
        {
            options.Google.ServiceAccount = configuration["Google:ServiceAccount"];

            var apple = configuration.GetSection("Apple");
            options.Apple.TeamId = apple["TeamId"];
            options.Apple.KeyId = apple["KeyId"];
            options.Apple.PrivateKey = apple["PrivateKey"];
            options.Apple.UseSandbox = bool.TryParse(apple["UseSandbox"], out var useSandbox) && useSandbox;
            foreach (var bundleId in apple.GetSection("BundleIds").GetChildren())
                options.Apple.BundleIds[bundleId.Key] = bundleId.Value ?? string.Empty;

            foreach (var application in configuration.GetSection("Windows:Applications").GetChildren())
                options.Windows.Applications[application.Key] = new WindowsPushCredentials { PackageSid = application["PackageSid"], ClientSecret = application["ClientSecret"] };

            options.Web.Contact = configuration["Web:Contact"];
            if (configuration.GetSection("Web:AllowedHosts").GetChildren().Select(host => host.Value).OfType<string>().ToList() is { Count: > 0 } hosts)
                options.Web.AllowedHosts = hosts;
        });
    }

    /// <summary>
    /// Also sends notifications to applications that are closed, as notifications of the operating system or the browser. A
    /// push service without its settings is not used.
    /// </summary>
    /// <param name="builder">The notification server.</param>
    /// <param name="configure">Sets the keys of the push services.</param>
    /// <returns>The notification server.</returns>
    public static INotificationServerBuilder AddPush(this INotificationServerBuilder builder, Action<NotificationPushOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new NotificationPushOptions();
        configure(options);

        var services = builder.Services;
        services.AddDataProtection();
        services.AddSingleton(options);
        services.AddSingleton<PushSender>();
        services.AddSingleton<INotificationPushChannel, GooglePushChannel>();
        services.AddSingleton<INotificationPushChannel, ApplePushChannel>();
        services.AddSingleton<INotificationPushChannel, WindowsPushChannel>();
        services.AddSingleton<INotificationPushChannel, WebPushChannel>();

        // The addresses of the devices are secrets too, and they are part of the address of the request.
        services.AddHttpClient(PushSender.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.All,
                EnableMultipleHttp2Connections = true,
                PooledConnectionLifetime = TimeSpan.FromMinutes(15)
            })
            .RemoveAllLoggers();

        return builder;
    }
}
