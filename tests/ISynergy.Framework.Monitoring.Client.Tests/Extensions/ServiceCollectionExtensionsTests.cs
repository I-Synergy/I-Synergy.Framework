using ISynergy.Framework.Monitoring.Client.Abstractions.Services;
using ISynergy.Framework.Monitoring.Client.Extensions;
using ISynergy.Framework.Monitoring.Client.Tests.Fixtures;
using ISynergy.Framework.Monitoring.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Monitoring.Client.Tests.Extensions;

/// <summary>
/// Tests the registration of the SignalR monitoring client. Only the container is built; no hub connection is opened.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsTests
{
    private static IConfiguration CreateConfiguration(string key, string value) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [key] = value })
            .Build();

    private static ServiceProvider BuildProvider(IServiceCollection services)
    {
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        return services.BuildServiceProvider(validateScopes: true);
    }

    [TestMethod]
    public void AddMonitorSignalRIntegration_Always_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddMonitorSignalRIntegration<TestClientMonitorService>(
            CreateConfiguration("ClientMonitorOptions:EndpointUrl", "https://monitor.test/hub"));

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddMonitorSignalRIntegration_EndpointConfigured_BindsTheEndpointUrl()
    {
        var services = new ServiceCollection();
        services.AddMonitorSignalRIntegration<TestClientMonitorService>(
            CreateConfiguration("ClientMonitorOptions:EndpointUrl", "https://monitor.test/hub"));
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<ClientMonitorOptions>>().Value;

        Assert.AreEqual("https://monitor.test/hub", options.EndpointUrl);
    }

    [TestMethod]
    public void AddMonitorSignalRIntegration_EndpointMissing_KeepsTheEmptyDefault()
    {
        var services = new ServiceCollection();
        services.AddMonitorSignalRIntegration<TestClientMonitorService>(
            CreateConfiguration("Other:Key", "value"));
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<ClientMonitorOptions>>().Value;

        Assert.AreEqual(string.Empty, options.EndpointUrl);
    }

    [TestMethod]
    public void AddMonitorSignalRIntegration_WithPrefix_BindsFromThePrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddMonitorSignalRIntegration<TestClientMonitorService>(
            CreateConfiguration("Monitoring:ClientMonitorOptions:EndpointUrl", "https://prefixed.test/hub"),
            "Monitoring:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<ClientMonitorOptions>>().Value;

        Assert.AreEqual("https://prefixed.test/hub", options.EndpointUrl);
    }

    [TestMethod]
    public void AddMonitorSignalRIntegration_WithPrefix_IgnoresTheUnprefixedSection()
    {
        var services = new ServiceCollection();
        services.AddMonitorSignalRIntegration<TestClientMonitorService>(
            CreateConfiguration("ClientMonitorOptions:EndpointUrl", "https://monitor.test/hub"),
            "Monitoring:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<ClientMonitorOptions>>().Value;

        Assert.AreEqual(string.Empty, options.EndpointUrl);
    }

    [TestMethod]
    public void AddMonitorSignalRIntegration_Resolved_PassesTheBoundOptionsToTheService()
    {
        var services = new ServiceCollection();
        services.AddMonitorSignalRIntegration<TestClientMonitorService>(
            CreateConfiguration("ClientMonitorOptions:EndpointUrl", "https://monitor.test/hub"));
        using var provider = BuildProvider(services);

        var service = provider.GetRequiredService<TestClientMonitorService>();

        Assert.AreEqual("https://monitor.test/hub", service.EndpointUrl);
    }

    [TestMethod]
    public void AddMonitorSignalRIntegration_Resolved_ExposesOneSingletonThroughTheInterface()
    {
        var services = new ServiceCollection();
        services.AddMonitorSignalRIntegration<TestClientMonitorService>(
            CreateConfiguration("ClientMonitorOptions:EndpointUrl", "https://monitor.test/hub"));
        using var provider = BuildProvider(services);

        var concrete = provider.GetRequiredService<TestClientMonitorService>();
        var viaInterface = provider.GetRequiredService<IClientMonitorService>();

        Assert.AreSame(concrete, viaInterface);
        Assert.AreSame(viaInterface, provider.GetRequiredService<IClientMonitorService>());
    }

    [TestMethod]
    public void AddMonitorSignalRIntegration_InterfaceAlreadyRegistered_KeepsTheExistingService()
    {
        var existing = new TestClientMonitorService(
            Microsoft.Extensions.Options.Options.Create(new ClientMonitorOptions { EndpointUrl = "https://existing.test/hub" }),
            NullLogger<ISynergy.Framework.Monitoring.Client.Services.BaseClientMonitorService>.Instance);
        var services = new ServiceCollection();
        services.AddSingleton<IClientMonitorService>(existing);
        services.AddMonitorSignalRIntegration<TestClientMonitorService>(
            CreateConfiguration("ClientMonitorOptions:EndpointUrl", "https://monitor.test/hub"));
        using var provider = BuildProvider(services);

        Assert.AreSame(existing, provider.GetRequiredService<IClientMonitorService>());
    }
}
