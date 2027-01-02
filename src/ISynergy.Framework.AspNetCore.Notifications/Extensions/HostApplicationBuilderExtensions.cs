using ISynergy.Framework.AspNetCore.Monitoring.Abstractions;
using ISynergy.Framework.AspNetCore.Monitoring.Extensions;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.AspNetCore.Notifications.Push;
using ISynergy.Framework.AspNetCore.Notifications.Services;
using ISynergy.Framework.Notifications.Messages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;

namespace ISynergy.Framework.AspNetCore.Notifications.Extensions;

/// <summary>
/// Registers the notification server.
/// </summary>
public static class HostApplicationBuilderExtensions
{
    /// <summary>The name of the rate limit on the addresses of the notification server.</summary>
    internal const string RateLimitPolicy = "ISynergy.Framework.Notifications";

    /// <summary>
    /// Adds sending notifications to the users of applications. Add the tables to the database context with
    /// <see cref="ModelBuilderExtensions.ApplyNotifications(ModelBuilder, string?)"/>, the addresses with
    /// <see cref="EndpointRouteBuilderExtensions.MapNotifications"/>, and show <c>NotificationConsole</c> on a page for
    /// administrators.
    /// </summary>
    /// <typeparam name="TContext">The database context that holds the tables. It is registered by the application.</typeparam>
    /// <param name="builder">The application builder.</param>
    /// <param name="configure">Sets the administrators and where the applications and users come from.</param>
    /// <returns>A builder to add ways of delivery.</returns>
    /// <remarks>
    /// The live connection uses the monitor hub, which from now on accepts connections without a sign-in and users without a
    /// tenant. Such a connection joins no user or tenant group, and only hears that there is something new to fetch.
    /// </remarks>
    /// <exception cref="InvalidOperationException">A required setting is missing.</exception>
    public static INotificationServerBuilder AddNotificationServer<TContext>(
        this IHostApplicationBuilder builder,
        Action<NotificationServerOptions> configure)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new NotificationServerOptions();
        configure(options);

        if (string.IsNullOrWhiteSpace(options.AdministratorPolicy))
            throw new InvalidOperationException($"Set {nameof(NotificationServerOptions)}.{nameof(NotificationServerOptions.AdministratorPolicy)} to the policy of the administrators who may send notifications.");

        if (options.AudienceProviderType is null)
            throw new InvalidOperationException($"Call {nameof(NotificationServerOptions)}.{nameof(NotificationServerOptions.UseAudiences)} with the class that knows the applications and users.");

        var services = builder.Services;

        services.AddSingleton(options);
        services.TryAddSingleton(TimeProvider.System);
        services.AddAuthorization();

        services.AddScoped(typeof(INotificationAudienceProvider), options.AudienceProviderType);
        if (options.AuditorType is not null)
            services.AddScoped(typeof(INotificationAuditor), options.AuditorType);

        services.AddScoped<NotificationDraftValidator>();
        services.AddScoped<INotificationReader, NotificationReader<TContext>>();
        services.AddSingleton<PublicNotificationCache>();
        services.AddSingleton<NotificationBroadcaster>();
        services.AddSingleton<NotificationScheduler<TContext>>();
        services.AddHostedService(provider => provider.GetRequiredService<NotificationScheduler<TContext>>());
        services.AddSingleton<INotificationManager, NotificationManager<TContext>>();

        // These do nothing until AddPush adds the push services.
        services.AddScoped<INotificationDevices, NotificationDevices<TContext>>();
        services.AddSingleton<IWebPushKeyStore, WebPushKeyStore<TContext>>();
        services.AddSingleton<NotificationPusher<TContext>>();
        services.AddSingleton<INotificationPusher>(provider => provider.GetRequiredService<NotificationPusher<TContext>>());
        services.AddHostedService(provider => provider.GetRequiredService<NotificationPusher<TContext>>());

        AddLiveConnection(services, options);
        AddRateLimit(services, options);

        return new NotificationServerBuilder(services);
    }

    private static void AddLiveConnection(IServiceCollection services, NotificationServerOptions options)
    {
        services.AddMonitorSignalR<NotificationSignal>(monitor =>
        {
            monitor.AllowAnonymous = true;
            monitor.RequireTenant = false;
        });

        if (options.AuthenticationScheme is not null)
            services.Configure<MonitorSignalROptions>(monitor => monitor.AuthenticationScheme = options.AuthenticationScheme);

        services.AddSingleton<IMonitorGroupProvider, NotificationGroupProvider>();
    }

    private static void AddRateLimit(IServiceCollection services, NotificationServerOptions options) =>
        services.AddRateLimiter(limiter => limiter.AddPolicy(RateLimitPolicy, context =>
            RateLimitPartition.GetFixedWindowLimiter(
                GetCaller(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.RequestsPerMinute,
                    Window = TimeSpan.FromMinutes(1)
                })));

    /// <summary>Gets the network address of the caller. One subscriber has a whole /64 of IPv6, so that counts as one.</summary>
    private static IPAddress GetCaller(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress ?? IPAddress.None;

        if (address.IsIPv4MappedToIPv6)
            return address.MapToIPv4();

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address;

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();
        return new IPAddress(bytes);
    }
}
