using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.OpenTelemetry.Constants;
using ISynergy.Framework.OpenTelemetry.Models;
using ISynergy.Framework.OpenTelemetry.Sentry.Converters;
using ISynergy.Framework.OpenTelemetry.Sentry.Processors;
using Microsoft.Extensions.Configuration;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;
using Sentry.OpenTelemetry;

namespace ISynergy.Framework.OpenTelemetry.Sentry.Extensions;

/// <summary>
/// Extension methods for adding Sentry exporter to telemetry.
/// </summary>
public static class SentryTelemetryExtensions
{
    /// <summary>
    /// Adds the Sentry exporter to the telemetry pipeline.
    /// </summary>
    /// <param name="telemetryBuilder">The telemetry builder.</param>
    /// <param name="telemetryExporterOptions">
    /// Optional action to configure the Sentry options. It runs on the options the SDK is started with, so every
    /// setting applies, including callbacks such as <c>SetBeforeSend</c>.
    /// </param>
    /// <returns>The telemetry builder for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Log attributes are sent as event tags only when <c>SendDefaultPii</c> is <c>true</c>.
    /// </para>
    /// <para>
    /// <strong>AOT/Trimming notice:</strong> <c>SentrySdk.Init</c> and the Sentry SDK may use reflection
    /// internally and may not be fully AOT-annotated depending on the Sentry package version in use.
    /// Applications targeting <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> should verify the installed
    /// Sentry package version ships with trimmer-safe annotations, and suppress <c>IL2026</c> and <c>IL3050</c>
    /// warnings at the call site if required.
    /// </para>
    /// </remarks>
    public static TelemetryBuilder AddSentryExporter(
        this TelemetryBuilder telemetryBuilder,
        Action<SentryOptions>? telemetryExporterOptions = null) =>
        telemetryBuilder.AddSentryExporter(telemetryExporterOptions, includeLogAttributes: false);

    /// <summary>
    /// Adds the Sentry exporter to the telemetry pipeline, choosing whether log attributes are sent.
    /// </summary>
    /// <param name="telemetryBuilder">The telemetry builder.</param>
    /// <param name="telemetryExporterOptions">Action to configure the Sentry options, or <c>null</c>.</param>
    /// <param name="includeLogAttributes">
    /// <c>true</c> to send each log attribute of an Error or Critical record as an event tag. Attributes are also sent
    /// when <c>SendDefaultPii</c> is <c>true</c>.
    /// </param>
    /// <returns>The telemetry builder for chaining.</returns>
    /// <remarks>
    /// The AOT and trimming notice of the other overload applies.
    /// </remarks>
    public static TelemetryBuilder AddSentryExporter(
        this TelemetryBuilder telemetryBuilder,
        Action<SentryOptions>? telemetryExporterOptions,
        bool includeLogAttributes)
    {
        Argument.IsNotNull(telemetryBuilder);

        // IConfiguration.Bind(object) uses reflection over the target's property graph, which
        // NativeAOT trimming silently breaks (properties are left at their defaults instead of
        // throwing) -- most importantly Dsn, which then reads as null/empty below and disables
        // Sentry entirely with no error anywhere. Read each value explicitly instead.
        var options = new SentryOptions();
        var telemetrySection = telemetryBuilder.Configuration.GetSection(TelemetryConstants.TelemetrySection);
        options.Dsn = telemetrySection.GetNullableString(nameof(SentryOptions.Dsn), options.Dsn);
        options.Environment = telemetrySection.GetNullableString(nameof(SentryOptions.Environment), options.Environment);
        options.Release = telemetrySection.GetNullableString(nameof(SentryOptions.Release), options.Release);
        options.SampleRate = telemetrySection.GetNullableParsable<float>(nameof(SentryOptions.SampleRate), options.SampleRate);
        options.TracesSampleRate = telemetrySection.GetNullableParsable<double>(nameof(SentryOptions.TracesSampleRate), options.TracesSampleRate);
        options.MaxBreadcrumbs = telemetrySection.GetParsable(nameof(SentryOptions.MaxBreadcrumbs), options.MaxBreadcrumbs);
        options.Debug = telemetrySection.GetParsable(nameof(SentryOptions.Debug), options.Debug);
        options.AttachStacktrace = telemetrySection.GetParsable(nameof(SentryOptions.AttachStacktrace), options.AttachStacktrace);
        options.SendDefaultPii = telemetrySection.GetParsable(nameof(SentryOptions.SendDefaultPii), options.SendDefaultPii);
        options.IsGlobalModeEnabled = telemetrySection.GetParsable(nameof(SentryOptions.IsGlobalModeEnabled), options.IsGlobalModeEnabled);
        options.DeduplicateMode = telemetrySection.GetEnum(nameof(SentryOptions.DeduplicateMode), options.DeduplicateMode);
        options.MaxQueueItems = telemetrySection.GetParsable(nameof(SentryOptions.MaxQueueItems), options.MaxQueueItems);
        options.ShutdownTimeout = telemetrySection.GetParsable(nameof(SentryOptions.ShutdownTimeout), options.ShutdownTimeout);

        telemetryExporterOptions?.Invoke(options);

        if (string.IsNullOrWhiteSpace(options.Dsn))
            return telemetryBuilder;

        // Register a custom JSON converter for KeyValuePair<,>. System.Text.Json cannot
        // serialize KeyValuePair natively (its constructor parameter names are null).
        // On iOS, the device context collected by Sentry contains KeyValuePair<string, bool>
        // values that would otherwise cause a NotSupportedException during serialization.
        //
        // This goes through Sentry's own registration point rather than
        // JsonSerializerOptions.Default: that instance is created read-only, so
        // Converters.Add on it throws InvalidOperationException ("...is read-only or has
        // already been used in serialization or deserialization") and faults every host
        // startup that configures a DSN.
        options.AddJsonConverter(new KeyValuePairJsonConverterFactory());
        options.UseOtlp();

        // The SDK starts with the instance the caller configured, so no setting is lost in a copy.
        SentrySdk.Init(options);

        telemetryBuilder.OpenTelemetryBuilder.WithTracing(tracerProviderBuilder =>
        {
            tracerProviderBuilder.AddSentryOtlpExporter(options.Dsn);
        });

        telemetryBuilder.OpenTelemetryBuilder.WithMetrics(meterProviderBuilder =>
        {
            // Sentry doesn't yet have direct OpenTelemetry metrics integration
            // Default implementation is empty and can be expanded when Sentry adds metrics support
        });

        telemetryBuilder.OpenTelemetryBuilder.WithLogging(loggerProviderBuilder =>
        {
            // Check if there's a specific extension method for OpenTelemetry logging
            // If not available, add a processor to convert logs to Sentry events
            loggerProviderBuilder.AddProcessor(new OpenTelemetryLogProcessor(includeLogAttributes || options.SendDefaultPii));
        });

        return telemetryBuilder;
    }
}