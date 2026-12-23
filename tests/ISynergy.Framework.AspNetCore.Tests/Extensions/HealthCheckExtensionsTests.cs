using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using System.Text.Json;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

[TestClass]
public class HealthCheckExtensionsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task MapTelemetryHealthChecks_CheckDataOfAnyType_ReportsEveryValueAsText()
    {
        using var host = new HostBuilder()
            .ConfigureWebHost(webHost =>
            {
                webHost.UseTestServer();
                webHost.ConfigureServices(services =>
                    services.AddHealthChecks().AddCheck("custom", () => HealthCheckResult.Healthy("ok", new Dictionary<string, object>
                    {
                        ["count"] = 5,
                        ["state"] = new CheckState("warm")
                    })));
                webHost.Configure(app => app.MapTelemetryHealthChecks("/health", includeDetails: true));
            })
            .Build();
        await host.StartAsync(TestContext.CancellationToken);
        using var client = host.GetTestClient();

        var body = await client.GetStringAsync("/health", TestContext.CancellationToken);

        using var document = JsonDocument.Parse(body);
        var data = document.RootElement.GetProperty("Info")[0].GetProperty("Data");
        Assert.AreEqual("5", data.GetProperty("count").GetString());
        Assert.AreEqual("CheckState { Name = warm }", data.GetProperty("state").GetString());
    }

    [TestMethod]
    public async Task MapTelemetryHealthChecks_ByDefault_ReportsOnlyNameStatusAndDuration()
    {
        using var host = new HostBuilder()
            .ConfigureWebHost(webHost =>
            {
                webHost.UseTestServer();
                webHost.ConfigureServices(services =>
                    services.AddHealthChecks().AddCheck("custom", () => HealthCheckResult.Healthy("internal description", new Dictionary<string, object>
                    {
                        ["endpoint"] = "internal value"
                    })));
                webHost.Configure(app => app.MapTelemetryHealthChecks("/health"));
            })
            .Build();
        await host.StartAsync(TestContext.CancellationToken);
        using var client = host.GetTestClient();

        var body = await client.GetStringAsync("/health", TestContext.CancellationToken);

        using var document = JsonDocument.Parse(body);
        var names = document.RootElement.GetProperty("Info")[0].EnumerateObject().Select(p => p.Name).ToArray();
        Assert.AreSequenceEqual(SummaryProperties, names);
        Assert.DoesNotContain("internal", body);
    }

    private static readonly string[] SummaryProperties = ["Key", "Status", "Duration"];

    private sealed record CheckState(string Name)
    {
        public override string ToString() => $"CheckState {{ Name = {Name} }}";
    }
}
