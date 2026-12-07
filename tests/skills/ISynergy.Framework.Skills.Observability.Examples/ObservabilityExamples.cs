#region observability.usings
using ISynergy.Framework.AspNetCore.Extensions;
using ISynergy.Framework.AspNetCore.Monitoring.Extensions;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Monitoring.Abstractions.Services;
using ISynergy.Framework.Monitoring.Client.Abstractions.Services;
using ISynergy.Framework.Monitoring.Client.Extensions;
using ISynergy.Framework.Monitoring.Client.Services;
using ISynergy.Framework.Monitoring.Messages;
using ISynergy.Framework.Monitoring.Options;
using ISynergy.Framework.OpenTelemetry.ApplicationInsights.Extensions;
using ISynergy.Framework.OpenTelemetry.Extensions;
using ISynergy.Framework.OpenTelemetry.Models;
using ISynergy.Framework.OpenTelemetry.Sentry.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
#endregion

namespace ISynergy.Framework.Skills.Observability.Examples;

#region observability.monitor.event
public sealed record OrderChangedEvent(Guid OrderId, string Status);
#endregion

#region observability.monitor.client-service
public sealed class DashboardMonitorService(IOptions<ClientMonitorOptions> options, ILogger<BaseClientMonitorService> logger)
    : BaseClientMonitorService(options, logger)
{
    public override void OnConnected(HubMessage message)
    {
    }

    public override void OnDisconnected(HubMessage message)
    {
    }
}
#endregion

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-observability/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class ObservabilityExamples
{
    public static TelemetryBuilder RegisterTelemetry(WebApplicationBuilder builder, IInfoService infoService)
    {
#region observability.telemetry
        TelemetryBuilder telemetry = builder.Logging.AddTelemetry(builder, infoService);

        telemetry
            .AddOtlpExporter()
            .AddApplicationInsightsExporter()
            .AddSentryExporter(options => options.SendDefaultPii = false);
#endregion

        return telemetry;
    }

    public static void RegisterMonitorHub(WebApplicationBuilder builder)
    {
#region observability.monitor.hub
        builder.AddMonitorSignalR<OrderChangedEvent>();
#endregion
    }

    public static void UseMonitorHub(WebApplication app)
    {
#region observability.monitor.pipeline
        app.UseRouting();
        app.UseMonitorSignalR();
#endregion
    }

    public static Task PublishOrderChangedAsync(IMonitorService<OrderChangedEvent> monitor, Guid tenantId, OrderChangedEvent data, CancellationToken cancellationToken)
    {
#region observability.monitor.publish
        return monitor.PublishAsync(tenantId.ToString(), "OrderChanged", data, cancellationToken);
#endregion
    }

    public static void RegisterMonitorClient(IServiceCollection services, IConfiguration configuration)
    {
#region observability.monitor.client
        services.AddMonitorSignalRIntegration<DashboardMonitorService>(configuration);
#endregion
    }

    public static Task ConnectMonitorAsync(IClientMonitorService monitor, string accessToken)
    {
#region observability.monitor.connect
        return monitor.ConnectAsync(accessToken, connection => connection.On<OrderChangedEvent>("OrderChanged", _ => { }));
#endregion
    }
}
