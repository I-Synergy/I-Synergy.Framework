using ISynergy.Framework.AspNetCore.Monitoring.Options;
using Microsoft.Extensions.Hosting;

namespace ISynergy.Framework.AspNetCore.Monitoring.Extensions;

public static class HostApplicationBuilderExtensions
{

    /// <summary>
    /// Adds monitoring with SignalR integration.
    /// </summary>
    /// <param name="builder"></param>
    /// <returns></returns>
    /// <param name="configure">Optional configuration of the hub: the authentication scheme, the tenant claim and detailed errors.</param>
    public static IHostApplicationBuilder AddMonitorSignalR<TEntity>(this IHostApplicationBuilder builder, Action<MonitorSignalROptions>? configure = null)
        where TEntity : class
    {
        builder.Services.AddMonitorSignalR<TEntity>(configure);
        return builder;
    }
}
