using ISynergy.Framework.AspNetCore.Monitoring.Hubs;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.AspNetCore.Monitoring.Services;
using ISynergy.Framework.Monitoring.Abstractions.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.AspNetCore.Monitoring.Extensions;

/// <summary>
/// Service collection extensions for monitoring with SignalR
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds monitoring with SignalR integration.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional configuration of the hub: the authentication scheme, the tenant claim and detailed errors.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddMonitorSignalR<TEntity>(this IServiceCollection services, Action<MonitorSignalROptions>? configure = null)
        where TEntity : class
    {
        services.AddLogging();
        services.AddRouting();

        services.AddOptions<MonitorSignalROptions>();
        if (configure is not null)
            services.Configure(configure);

        services.AddSignalR();

        // Detailed errors stay off unless the application opts in through MonitorSignalROptions.
        services.AddOptions<HubOptions>()
            .Configure<IOptions<MonitorSignalROptions>>((hubOptions, monitorOptions) =>
                hubOptions.EnableDetailedErrors = monitorOptions.Value.EnableDetailedErrors);

        services.TryAddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        // SignalR sets Context, Clients and Groups on the hub for every invocation, so each invocation needs its own instance.
        services.TryAddTransient<MonitorHub>();
        services.TryAddSingleton<IMonitorService<TEntity>, MonitorService<TEntity>>();

        return services;
    }
}
