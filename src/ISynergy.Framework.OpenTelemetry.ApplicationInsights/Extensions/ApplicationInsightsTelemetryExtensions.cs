using ISynergy.Framework.Core.Extensions;
using Azure.Core;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.Exporter;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.OpenTelemetry.Constants;
using ISynergy.Framework.OpenTelemetry.Models;
using Microsoft.Extensions.Configuration;
using OpenTelemetry.Metrics;
using System.Diagnostics.Metrics;

namespace ISynergy.Framework.OpenTelemetry.ApplicationInsights.Extensions;
/// <summary>
/// Extension methods for adding Application Insights exporter to telemetry.
/// </summary>
public static class ApplicationInsightsTelemetryExtensions
{
    /// <summary>
    /// The setting, below <c>Telemetry</c>, that also sends the metrics of the runtime and the libraries.
    /// </summary>
    private const string EnableDetailedMetrics = nameof(EnableDetailedMetrics);

    /// <summary>
    /// Meters with measurements for performance research. Azure stores each of them every minute, also when nothing happens.
    /// </summary>
    private static readonly string[] _detailedMeters =
    [
        "System.Runtime",
        "OpenTelemetry.Instrumentation.Runtime",
        "Microsoft.AspNetCore.Components",
        "Microsoft.AspNetCore.Components.Lifecycle",
        "Microsoft.AspNetCore.Components.Server.Circuits",
        "Microsoft.AspNetCore.MemoryPool",
        "Microsoft.AspNetCore.RateLimiting",
        "Microsoft.AspNetCore.Routing",
        "Microsoft.AspNetCore.Server.Kestrel",
        "Microsoft.EntityFrameworkCore"
    ];

    /// <summary>
    /// Instruments of the same kind, in meters whose request durations are kept.
    /// </summary>
    private static readonly string[] _detailedInstruments =
    [
        "http.client.active_requests",
        "http.client.connection.duration",
        "http.client.open_connections",
        "http.client.request.time_in_queue",
        "http.server.active_requests"
    ];

    /// <summary>
    /// Adds the Application Insights exporter to the telemetry pipeline.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Identity-based authentication is preferred. A credential is used when one is supplied to this
    /// method or when <c>Telemetry:UseManagedIdentity</c> is <c>true</c> (optionally with
    /// <c>Telemetry:ManagedIdentityClientId</c> for user-assigned identities). The
    /// <c>Telemetry:ConnectionString</c> is still required as the resource locator, including the
    /// ingestion endpoint; identity replaces the connection string's instrumentation key as the
    /// authentication mechanism rather than the connection string itself.
    /// </para>
    /// <para>
    /// <strong>AOT/Trimming notice:</strong> <see cref="DefaultAzureCredential"/> probes multiple
    /// credential providers at runtime using reflection and carries
    /// <c>[RequiresUnreferencedCode]</c>. Applications targeting
    /// <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> should pass an explicit credential such as
    /// <see cref="ManagedIdentityCredential"/> or set <c>Telemetry:ManagedIdentityClientId</c>.
    /// </para>
    /// <para>
    /// The metrics of the runtime and the libraries, such as garbage collection and open connections, are left out, because they
    /// fill the daily limit of a workspace while nothing happens. Request durations and the metrics of the application stay.
    /// <c>Telemetry:EnableDetailedMetrics</c> set to <c>true</c> sends all of them.
    /// </para>
    /// </remarks>
    /// <param name="telemetryBuilder">The telemetry builder.</param>
    /// <param name="telemetryExporterOptions">Optional callback to further configure the exporter.</param>
    /// <param name="credential">
    /// Optional credential used for identity-based authentication. Takes precedence over
    /// <c>Telemetry:UseManagedIdentity</c>.
    /// </param>
    /// <returns>The telemetry builder for chaining.</returns>
    public static TelemetryBuilder AddApplicationInsightsExporter(
        this TelemetryBuilder telemetryBuilder,
        Action<AzureMonitorExporterOptions>? telemetryExporterOptions = null,
        TokenCredential? credential = null)
    {
        Argument.IsNotNull(telemetryBuilder);

        // IConfiguration.Bind(object) uses reflection over the target's property graph, which
        // NativeAOT trimming silently breaks (properties are left at their defaults instead of
        // throwing) -- most importantly ConnectionString, which then reads as null/empty below
        // and disables this exporter entirely with no error anywhere. Read each value explicitly
        // instead. Transport/Diagnostics/Retry/RetryPolicy are complex Azure SDK types that
        // IConfiguration.Bind could never populate from flat JSON config either way, so they
        // aren't included here -- they keep whatever AzureMonitorExporterOptions defaults to.
        var options = new AzureMonitorExporterOptions();
        var telemetrySection = telemetryBuilder.Configuration.GetSection(TelemetryConstants.TelemetrySection);
        options.ConnectionString = telemetrySection.GetNullableString(nameof(AzureMonitorExporterOptions.ConnectionString), options.ConnectionString);
        options.SamplingRatio = telemetrySection.GetParsable(nameof(AzureMonitorExporterOptions.SamplingRatio), options.SamplingRatio);
        options.TracesPerSecond = telemetrySection.GetNullableParsable<double>(nameof(AzureMonitorExporterOptions.TracesPerSecond), options.TracesPerSecond);
        options.Version = telemetrySection.GetEnum(nameof(AzureMonitorExporterOptions.Version), options.Version);
        options.StorageDirectory = telemetrySection.GetNullableString(nameof(AzureMonitorExporterOptions.StorageDirectory), options.StorageDirectory);
        options.DisableOfflineStorage = telemetrySection.GetParsable(nameof(AzureMonitorExporterOptions.DisableOfflineStorage), options.DisableOfflineStorage);
        options.EnableLiveMetrics = telemetrySection.GetParsable(nameof(AzureMonitorExporterOptions.EnableLiveMetrics), options.EnableLiveMetrics);
        options.EnableTraceBasedLogsSampler = telemetrySection.GetParsable(nameof(AzureMonitorExporterOptions.EnableTraceBasedLogsSampler), options.EnableTraceBasedLogsSampler);
        options.EnableStandardMetrics = telemetrySection.GetParsable(nameof(AzureMonitorExporterOptions.EnableStandardMetrics), options.EnableStandardMetrics);
        options.EnablePerformanceCounters = telemetrySection.GetParsable(nameof(AzureMonitorExporterOptions.EnablePerformanceCounters), options.EnablePerformanceCounters);
        options.Credential = credential ?? CreateConfiguredCredential(telemetrySection);

        telemetryExporterOptions?.Invoke(options);

        // The connection string is the resource locator (ingestion endpoint and, historically, the
        // instrumentation key); identity changes the authentication mechanism, not the locator.
        if (string.IsNullOrWhiteSpace(options.ConnectionString))
            return telemetryBuilder;

        if (!telemetrySection.GetParsable(EnableDetailedMetrics, false))
        {
            telemetryBuilder.OpenTelemetryBuilder.WithMetrics(builder => builder
                .AddView(instrument => IsDetailed(instrument) ? MetricStreamConfiguration.Drop : null));
        }

        // Configure all telemetry types with the same options
        telemetryBuilder
            .OpenTelemetryBuilder
                .WithTracing(builder => builder
                    .AddAzureMonitorTraceExporter(target => options.Map(target)))
                .WithMetrics(builder => builder
                    .AddAzureMonitorMetricExporter(target => options.Map(target)))
                .WithLogging(builder => builder
                    .AddAzureMonitorLogExporter(target => options.Map(target)));

        return telemetryBuilder;
    }

    /// <summary>
    /// Whether an instrument is only useful for performance research.
    /// </summary>
    /// <param name="instrument">The instrument.</param>
    /// <returns><c>true</c> for an instrument that is left out by default.</returns>
    internal static bool IsDetailed(Instrument instrument) =>
        _detailedMeters.Contains(instrument.Meter.Name) || _detailedInstruments.Contains(instrument.Name);

    /// <summary>
    /// Creates an identity credential when <c>Telemetry:UseManagedIdentity</c> is enabled.
    /// </summary>
    /// <param name="telemetrySection">The telemetry configuration section.</param>
    /// <returns>
    /// The configured credential, or <c>null</c> when identity-based authentication is not enabled.
    /// </returns>
    private static TokenCredential? CreateConfiguredCredential(IConfigurationSection telemetrySection)
    {
        if (!telemetrySection.GetParsable("UseManagedIdentity", false))
            return null;

        var managedIdentityClientId = telemetrySection.GetNullableString("ManagedIdentityClientId", null);

        return string.IsNullOrWhiteSpace(managedIdentityClientId)
            ? new DefaultAzureCredential()
            : new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(managedIdentityClientId));
    }

    /// <summary>
    /// Copies all public settable properties from <paramref name="source"/> to <paramref name="target"/>.
    /// </summary>
    /// <param name="source">The source options to copy from.</param>
    /// <param name="target">The target options to copy to.</param>
    /// <remarks>
    /// Uses explicit property assignments instead of reflection to ensure AOT (Ahead-of-Time) compilation
    /// compatibility. Reflection-based property copying is blocked under AOT trimming.
    /// </remarks>
    private static void Map(this AzureMonitorExporterOptions source, AzureMonitorExporterOptions target)
    {
        target.ConnectionString = source.ConnectionString;
        target.Credential = source.Credential;
        target.SamplingRatio = source.SamplingRatio;
        target.TracesPerSecond = source.TracesPerSecond;
        target.Version = source.Version;
        target.StorageDirectory = source.StorageDirectory;
        target.DisableOfflineStorage = source.DisableOfflineStorage;
        target.EnableLiveMetrics = source.EnableLiveMetrics;
        target.EnableStandardMetrics = source.EnableStandardMetrics;
        target.EnablePerformanceCounters = source.EnablePerformanceCounters;
        target.EnableTraceBasedLogsSampler = source.EnableTraceBasedLogsSampler;
        target.Transport = source.Transport;
        target.RetryPolicy = source.RetryPolicy;
    }
}
