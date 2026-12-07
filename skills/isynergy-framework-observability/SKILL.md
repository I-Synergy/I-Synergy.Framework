---
name: isynergy-framework-observability
description: "I-Synergy Framework: Use when a project sends logs, traces, metrics or error reports from ISynergy.Framework through OpenTelemetry (ISynergy.Framework.OpenTelemetry), Azure Application Insights (ISynergy.Framework.OpenTelemetry.ApplicationInsights), Sentry (ISynergy.Framework.OpenTelemetry.Sentry), or streams live monitor events over SignalR (ISynergy.Framework.Monitoring, ISynergy.Framework.Monitoring.Client and the server hub in ISynergy.Framework.AspNetCore.Monitoring). Typical requests - configure the Telemetry section, add an OTLP, Application Insights or Sentry exporter, register the monitor hub or client, publish a monitor event to a tenant, connect a client, or explain why telemetry is missing. Key type names - TelemetryBuilder, AddTelemetry, AddOtlpExporter, AddApplicationInsightsExporter, AddSentryExporter, IMonitorService, AddMonitorSignalR, UseMonitorSignalR, BaseClientMonitorService, AddMonitorSignalRIntegration, ClientMonitorOptions."
---

# Observability

## Packages

- `ISynergy.Framework.OpenTelemetry`: the `TelemetryBuilder` and the OTLP exporter (`AddOtlpExporter`), the `Telemetry` configuration section, and a log processor that adds product name and version to each log record.
- `ISynergy.Framework.OpenTelemetry.ApplicationInsights`: `AddApplicationInsightsExporter` for traces, metrics and logs.
- `ISynergy.Framework.OpenTelemetry.Sentry`: `AddSentryExporter` for traces and for error logs as Sentry events.
- `ISynergy.Framework.AspNetCore` (extension `AddTelemetry`): creates the `TelemetryBuilder` with ASP.NET Core, HttpClient and runtime instrumentation. Add the exporters afterwards.
- `ISynergy.Framework.Monitoring`: contracts - `IMonitorService<TEntity>`, `HubMessage`, `MonitorEvents`, `ClientMonitorOptions`.
- `ISynergy.Framework.Monitoring.Client`: `BaseClientMonitorService` (a SignalR client you subclass) and `AddMonitorSignalRIntegration`.
- `ISynergy.Framework.AspNetCore.Monitoring`: `AddMonitorSignalR<TEntity>` and `UseMonitorSignalR()`, which maps the hub at `/monitor`.

Targets net10.0 and net11.0. The OpenTelemetry and Monitoring.Client projects are Native AOT compatible; the server monitor hub does not declare Native AOT compatibility.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG entry before relying on a detail below.

Changes in the `Unreleased` section of CHANGELOG.md that affect these packages:

- `UserContextEnrichingLogProcessor` adds user, tenant and PII attributes only when `IncludeUserContext` is true (default false). The samples ship `SendDefaultPii: false`.
- `ISynergy.Framework.OpenTelemetry.ApplicationInsights` prefers managed identity when `UseManagedIdentity` is true. The connection string is still required; it is the ingestion locator.
- The Sentry exporter moved from the obsolete `Sentry.OpenTelemetry` API to `Sentry.OpenTelemetry.Exporter`.
- `IsAotCompatible` is withdrawn for `ISynergy.Framework.AspNetCore.Monitoring`.

## Configuration

Exporters read the `Telemetry` section, and the monitor client reads `ClientMonitorOptions`. Keep secrets (`Headers`, `ConnectionString`, `Dsn`) in user-secrets or environment variables.

```json
{
  "Telemetry": {
    "Endpoint": "https://otel-collector.example.com:4317",
    "ConnectionString": "<application insights connection string>",
    "Dsn": "<sentry dsn>",
    "SendDefaultPii": false
  },
  "ClientMonitorOptions": {
    "EndpointUrl": "https://api.example.com/monitor"
  }
}
```

Other keys: OTLP `Headers`, `Protocol`, `TimeoutMilliseconds`, `ExportProcessorType`, and `BatchExportProcessorOptions`; Application Insights `UseManagedIdentity`, `ManagedIdentityClientId`, `SamplingRatio`, `TracesPerSecond`, `EnableLiveMetrics`, `StorageDirectory` and `DisableOfflineStorage`; Sentry `Environment`, `Release`, `SampleRate`, `TracesSampleRate`, `Debug`, `AttachStacktrace`, `MaxQueueItems` and `ShutdownTimeout`. The exporter reads each key explicitly; unknown keys are ignored.

## Telemetry

<!-- example: observability.usings -->
```csharp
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
```

<!-- example: observability.telemetry -->
```csharp
TelemetryBuilder telemetry = builder.Logging.AddTelemetry(builder, infoService);

telemetry
    .AddOtlpExporter()
    .AddApplicationInsightsExporter()
    .AddSentryExporter(options => options.SendDefaultPii = false);
```

- `AddTelemetry` takes the host builder and an `IInfoService` (product name and version go into the resource). It adds the console exporters in Development only.
- Each exporter is optional and does nothing without its configuration: no `Telemetry:Endpoint` (or one that is not an absolute URI), no connection string, or no DSN. The skip is silent in Release; a `Debug.WriteLine` is the only trace. When telemetry is missing, check these keys first.
- A malformed endpoint such as `localhost:4317` (no scheme) is accepted as an absolute URI and fails at export time, not at startup.
- The exporters take optional `Action<...>` overrides that run after the configuration is read.
- `AddSentryExporter` calls the global `SentrySdk.Init` and adds a log processor that sends every Error and Critical record as a Sentry event. Each log attribute becomes a Sentry tag. `SendDefaultPii` does not change that, so keep sensitive values out of log attributes.
- `UserContextEnrichingLogProcessor` is public but not registered by `AddTelemetry`. It replaces each record's attribute list with its own attributes, so the values from the message template are lost for the exporter. Do not register it until that is fixed.
- The Application Insights credential is created from `UseManagedIdentity` even when the exporter is not used, and `DefaultAzureCredential` is not trim-safe.

## Monitor hub (server)

<!-- example: observability.monitor.event -->
```csharp
public sealed record OrderChangedEvent(Guid OrderId, string Status);
```

<!-- example: observability.monitor.hub -->
```csharp
builder.AddMonitorSignalR<OrderChangedEvent>();
```

<!-- example: observability.monitor.pipeline -->
```csharp
app.UseRouting();
app.UseMonitorSignalR();
```

<!-- example: observability.monitor.publish -->
```csharp
return monitor.PublishAsync(tenantId.ToString(), "OrderChanged", data, cancellationToken);
```

- The hub is `[Authorize(AuthenticationSchemes = "OpenIddict.Validation.AspNetCore")]`. The scheme name is fixed. An application that uses JWT bearer only must register that scheme, or every connection is refused. The `ISynergy.Framework.Monitoring` sample registers no authentication, so its hub refuses clients.
- On connect, the hub reads the tenant and user id claims with `GetTenantId()` and `GetUserId()`. Each must be present exactly once, or the connection fails. The claim names are `tenant` and `user`.
- The hub adds each connection to a group named by the tenant and a group named by the user (`Guid.ToString()`). Publish to the tenant's group by passing `tenantId.ToString()` as the channel. The channel is not checked: build it from trusted server data only.
- On connect and disconnect, the hub sends `Connected` or `Disconnected` with the user name to the other connections in the tenant group.
- The hub sets `EnableDetailedErrors = true`. For production, turn it off by configuring `HubOptions` after `AddMonitorSignalR` (`services.Configure<HubOptions>(o => o.EnableDetailedErrors = false)`).
- `OnDisconnectedAsync` uses the tenant id where it should use the user id for the user group. SignalR removes a connection from its groups on disconnect, so the effect is small.

## Monitor client

<!-- example: observability.monitor.client-service -->
```csharp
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
```

<!-- example: observability.monitor.client -->
```csharp
services.AddMonitorSignalRIntegration<DashboardMonitorService>(configuration);
```

<!-- example: observability.monitor.connect -->
```csharp
return monitor.ConnectAsync(accessToken, connection => connection.On<OrderChangedEvent>("OrderChanged", _ => { }));
```

- Subclass `BaseClientMonitorService`. Its constructor must take `IOptions<ClientMonitorOptions>` and `ILogger<BaseClientMonitorService>`, and the two abstract methods receive the hub's `Connected` and `Disconnected` messages.
- `ConnectAsync` creates a new `HubConnection` each time and overwrites the previous one without disposing it. Call `DisconnectAsync()` before connecting again.
- The access token is captured once. The connection passes the same string on every reconnect, so after the token expires the reconnect fails. Reconnect by calling `DisconnectAsync()` and then `ConnectAsync` with a fresh token.
- Handlers registered in the `connectionAction` callback receive the events the server sends with the matching name; `Connected` and `Disconnected` are handled by the subclass.

## Behavior that surprises

- Telemetry that is configured but silent usually has a missing key, a relative endpoint, or a Release build that hides the `Debug.WriteLine` skip message.
- Logs from any package still reach Sentry as events when they log at Error or Critical, whatever the PII setting.

## Not exhaustive

This skill covers the entry points. The OpenTelemetry instrumentation options, the Application Insights sampling and offline storage details, and the Sentry event mapping are not documented in full; read the exporter's own documentation for those.
