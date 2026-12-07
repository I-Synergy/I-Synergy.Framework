using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.OpenTelemetry.Extensions;
using ISynergy.Framework.OpenTelemetry.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using OpenTelemetry;

namespace ISynergy.Framework.OpenTelemetry.Extensions.Tests;

[TestClass]
public class OtlpTelemetryExtensionsTests
{
    [TestMethod]
    [DataRow("localhost:4317")]
    [DataRow("collector.example.com")]
    [DataRow("ftp://collector.example.com:4317")]
    public void AddOtlpExporter_ConfiguredEndpointWithoutHttpScheme_Throws(string endpoint)
    {
        var builder = CreateBuilder(new Dictionary<string, string?> { { "Telemetry:Endpoint", endpoint } });

        Assert.ThrowsExactly<InvalidOperationException>(() => builder.AddOtlpExporter());
    }

    [TestMethod]
    public void AddOtlpExporter_ConfiguredHttpEndpoint_ReturnsTheBuilder()
    {
        var builder = CreateBuilder(new Dictionary<string, string?> { { "Telemetry:Endpoint", "http://localhost:4317" } });

        var result = builder.AddOtlpExporter();

        Assert.AreSame(builder, result);
    }

    [TestMethod]
    public void AddOtlpExporter_NoEndpoint_ReturnsTheBuilderWithoutThrowing()
    {
        var builder = CreateBuilder(new Dictionary<string, string?>());

        var result = builder.AddOtlpExporter();

        Assert.AreSame(builder, result);
    }

    private static TelemetryBuilder CreateBuilder(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        return new TelemetryBuilder(new ServiceCollection().AddOpenTelemetry(), configuration, new Mock<IInfoService>().Object);
    }
}
