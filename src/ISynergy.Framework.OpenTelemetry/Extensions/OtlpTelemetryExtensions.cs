using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.OpenTelemetry.Constants;
using ISynergy.Framework.OpenTelemetry.Models;
using Microsoft.Extensions.Configuration;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace ISynergy.Framework.OpenTelemetry.Extensions;

/// <summary>
/// Extension methods for setting up OpenTelemetry integration.
/// </summary>
public static class OtlpTelemetryExtensions
{
    /// <summary>
    /// Adds an OTLP exporter to the telemetry pipeline.
    /// </summary>
    /// <param name="telemetryBuilder">The telemetry builder.</param>
    /// <param name="telemetryExporterOptions"></param>
    /// <returns>The telemetry builder for chaining.</returns>
    /// <remarks>
    /// Configuration keys are bound manually (trim-safe, no reflection): Endpoint, Headers,
    /// TimeoutMilliseconds, Protocol, ExportProcessorType and
    /// BatchExportProcessorOptions.{MaxQueueSize, ScheduledDelayMilliseconds, ExporterTimeoutMilliseconds, MaxExportBatchSize}.
    /// <c>Headers</c> keeps the OTLP <c>key1=value1,key2=value2</c> string format.
    /// NOTE: any property added to <see cref="OtlpExporterOptions"/> binding later must be bound explicitly here.
    /// </remarks>
    public static TelemetryBuilder AddOtlpExporter(
        this TelemetryBuilder telemetryBuilder,
        Action<OtlpExporterOptions>? telemetryExporterOptions = null)
    {
        Argument.IsNotNull(telemetryBuilder);

        var section = telemetryBuilder.Configuration.GetSection(TelemetryConstants.TelemetrySection);
        var options = new OtlpExporterOptions();

        ReadOptions(section, options);
        ReadBatchOptions(section, options);

        telemetryExporterOptions?.Invoke(options);

        // No endpoint means OTLP is not used: the exporter is not registered.
        if (options.Endpoint is null)
            return telemetryBuilder;

        // A value that is not an absolute http or https URI (for example "localhost:4317") is accepted by the
        // URI parser as a different scheme and fails only at export. Reject it here, where the configuration is read.
        if (!options.Endpoint.IsAbsoluteUri || (options.Endpoint.Scheme != Uri.UriSchemeHttp && options.Endpoint.Scheme != Uri.UriSchemeHttps))
            throw InvalidEndpoint();

        telemetryBuilder
            .OpenTelemetryBuilder
                .WithTracing(builder => builder
                        .AddOtlpExporter(otlpOptions => options.Map(otlpOptions)))
                .WithMetrics(builder => builder
                        .AddOtlpExporter(otlpOptions => options.Map(otlpOptions)))
                .WithLogging(builder => builder
                        .AddOtlpExporter(otlpOptions => options.Map(otlpOptions)));

        return telemetryBuilder;
    }

    /// <summary>
    /// Reads the exporter settings that are not batch settings from configuration.
    /// </summary>
    /// <param name="section">The telemetry configuration section.</param>
    /// <param name="options">The options to fill.</param>
    private static void ReadOptions(IConfigurationSection section, OtlpExporterOptions options)
    {
        if (section[nameof(OtlpExporterOptions.Endpoint)] is { Length: > 0 } endpointValue)
            options.Endpoint = ParseEndpoint(endpointValue);
        if (section[nameof(OtlpExporterOptions.Headers)] is { Length: > 0 } headers)
            options.Headers = headers;
        if (int.TryParse(section[nameof(OtlpExporterOptions.TimeoutMilliseconds)], out var timeoutMilliseconds))
            options.TimeoutMilliseconds = timeoutMilliseconds;
        if (Enum.TryParse<OtlpExportProtocol>(section[nameof(OtlpExporterOptions.Protocol)], ignoreCase: true, out var protocol))
            options.Protocol = protocol;
        if (Enum.TryParse<ExportProcessorType>(section[nameof(OtlpExporterOptions.ExportProcessorType)], ignoreCase: true, out var exportProcessorType))
            options.ExportProcessorType = exportProcessorType;
    }

    /// <summary>
    /// Reads the batch export processor settings from configuration, when the section exists.
    /// </summary>
    /// <param name="section">The telemetry configuration section.</param>
    /// <param name="options">The options to fill.</param>
    private static void ReadBatchOptions(IConfigurationSection section, OtlpExporterOptions options)
    {
        var batchSection = section.GetSection(nameof(OtlpExporterOptions.BatchExportProcessorOptions));
        if (!batchSection.Exists())
            return;

        var batch = options.BatchExportProcessorOptions;
        if (int.TryParse(batchSection[nameof(batch.MaxQueueSize)], out var maxQueueSize)) batch.MaxQueueSize = maxQueueSize;
        if (int.TryParse(batchSection[nameof(batch.ScheduledDelayMilliseconds)], out var scheduledDelay)) batch.ScheduledDelayMilliseconds = scheduledDelay;
        if (int.TryParse(batchSection[nameof(batch.ExporterTimeoutMilliseconds)], out var exporterTimeout)) batch.ExporterTimeoutMilliseconds = exporterTimeout;
        if (int.TryParse(batchSection[nameof(batch.MaxExportBatchSize)], out var maxExportBatchSize)) batch.MaxExportBatchSize = maxExportBatchSize;
    }

    /// <summary>
    /// Parses the configured endpoint.
    /// </summary>
    /// <param name="endpointValue">The configured endpoint value.</param>
    /// <returns>The absolute endpoint URI.</returns>
    /// <exception cref="InvalidOperationException">The value is not an absolute URI.</exception>
    private static Uri ParseEndpoint(string endpointValue)
    {
        if (!Uri.TryCreate(endpointValue, UriKind.Absolute, out var endpoint))
            throw InvalidEndpoint();

        return endpoint;
    }

    private static InvalidOperationException InvalidEndpoint() =>
        new($"{TelemetryConstants.TelemetrySection}:{nameof(OtlpExporterOptions.Endpoint)} must be an absolute http or https URI, for example http://localhost:4317.");

    /// <summary>
    /// Copies all public settable properties from <paramref name="source"/> to <paramref name="target"/>.
    /// </summary>
    /// <param name="source">The source options to copy from.</param>
    /// <param name="target">The target options to copy to.</param>
    /// <remarks>
    /// Uses explicit property assignments instead of reflection to ensure AOT (Ahead-of-Time) compilation
    /// compatibility. Reflection-based property copying is blocked under AOT trimming.
    /// </remarks>
    private static void Map(this OtlpExporterOptions source, OtlpExporterOptions target)
    {
        target.Endpoint = source.Endpoint;
        target.Headers = source.Headers;
        target.TimeoutMilliseconds = source.TimeoutMilliseconds;
        target.Protocol = source.Protocol;
        target.UserAgentProductIdentifier = source.UserAgentProductIdentifier;
        target.ExportProcessorType = source.ExportProcessorType;
        target.BatchExportProcessorOptions = source.BatchExportProcessorOptions;
        target.HttpClientFactory = source.HttpClientFactory;
    }
}
