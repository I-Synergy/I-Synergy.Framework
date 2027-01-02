using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Monitoring.Client.Abstractions.Services;
using ISynergy.Framework.Monitoring.Client.Services;
using ISynergy.Framework.Monitoring.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Monitoring.Client.Extensions;

/// <summary>
/// Service collection extensions for monitoring with SignalR
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds monitoring with SignalR integration.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="configuration"></param>
    /// <param name="prefix"></param>
    /// <returns></returns>
    public static IServiceCollection AddMonitorSignalRIntegration<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TClientMonitorService>(this IServiceCollection services, IConfiguration configuration, string prefix = "")
        where TClientMonitorService : BaseClientMonitorService, IClientMonitorService
    {
        services.AddOptions();
        services.ConfigureFromSection<ClientMonitorOptions>(configuration.GetSection($"{prefix}{nameof(ClientMonitorOptions)}"), BindOptions);
        services.TryAddSingleton<TClientMonitorService>();
        services.TryAddSingleton<IClientMonitorService>(s => s.GetRequiredService<TClientMonitorService>());
        return services;
    }

    private static void BindOptions(ClientMonitorOptions o, IConfiguration s)
    {
        o.EndpointUrl = s.GetString(nameof(ClientMonitorOptions.EndpointUrl), o.EndpointUrl);
        o.AutomaticReconnect = s.GetParsable(nameof(ClientMonitorOptions.AutomaticReconnect), o.AutomaticReconnect);
    }
}
