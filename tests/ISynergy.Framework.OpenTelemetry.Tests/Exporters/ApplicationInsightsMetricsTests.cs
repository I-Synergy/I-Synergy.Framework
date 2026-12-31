using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.OpenTelemetry.ApplicationInsights.Extensions;
using ISynergy.Framework.OpenTelemetry.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using System.Diagnostics.Metrics;

namespace ISynergy.Framework.OpenTelemetry.Exporters.Tests;

/// <summary>
/// Tests for the metrics that <see cref="ApplicationInsightsTelemetryExtensions"/> leaves out.
/// </summary>
[TestClass]
public class ApplicationInsightsMetricsTests
{
    [TestMethod]
    [DataRow(null, "http.server.request.duration,orders")]
    [DataRow("true", "http.server.active_requests,http.server.request.duration,kestrel.active_connections,orders")]
    public void AddApplicationInsightsExporter_SendsDetailedMetricsOnlyWhenAsked(string? setting, string expected)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telemetry:ConnectionString"] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://localhost/",
            ["Telemetry:DisableOfflineStorage"] = "true",
            ["Telemetry:EnableLiveMetrics"] = "false",
            ["Telemetry:EnablePerformanceCounters"] = "false",
            ["Telemetry:EnableStandardMetrics"] = "false",
            ["Telemetry:EnableDetailedMetrics"] = setting
        }).Build();
        var seen = new SeenMetrics();
        using var kestrel = new Meter("Microsoft.AspNetCore.Server.Kestrel");
        using var hosting = new Meter("Microsoft.AspNetCore.Hosting");
        using var application = new Meter("MyProduct");
        var services = new ServiceCollection();
        var builder = services.AddOpenTelemetry().WithMetrics(metrics => metrics
            .AddMeter(kestrel.Name, hosting.Name, application.Name)
            .AddReader(new BaseExportingMetricReader(seen)));

        new TelemetryBuilder(builder, configuration, Mock.Of<IInfoService>()).AddApplicationInsightsExporter();

        using var provider = services.BuildServiceProvider();
        var meterProvider = provider.GetRequiredService<MeterProvider>();
        kestrel.CreateCounter<int>("kestrel.active_connections").Add(1);
        hosting.CreateCounter<int>("http.server.active_requests").Add(1);
        hosting.CreateHistogram<double>("http.server.request.duration").Record(1);
        application.CreateCounter<int>("orders").Add(1);
        meterProvider.ForceFlush(1000);

        Assert.AreEqual(expected, string.Join(",", seen.Names.Order(StringComparer.Ordinal)));
    }

    private sealed class SeenMetrics : BaseExporter<Metric>
    {
        public HashSet<string> Names { get; } = [];

        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
                Names.Add(metric.Name);

            return ExportResult.Success;
        }
    }
}
