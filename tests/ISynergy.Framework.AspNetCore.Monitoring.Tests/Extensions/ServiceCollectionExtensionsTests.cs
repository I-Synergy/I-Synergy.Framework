using ISynergy.Framework.AspNetCore.Monitoring.Hubs;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.Monitoring.Abstractions.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.AspNetCore.Monitoring.Extensions;

[TestClass()]
public class ServiceCollectionExtensionsTests
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IServiceCollection _services;

    public ServiceCollectionExtensionsTests()
    {
        _services = new ServiceCollection();
        _services.AddMonitorSignalR<object>();
        _serviceProvider = _services.BuildServiceProvider();
    }

    [TestMethod()]
    public void AddMonitorSignalRTest()
    {
        Assert.IsNotNull(_serviceProvider.GetRequiredService<IMonitorService<object>>());
        Assert.IsNotNull(_serviceProvider.GetRequiredService<MonitorHub>());
    }

    [TestMethod()]
    public void AddMonitorSignalR_Default_CreatesAHubForEveryInvocation()
    {
        // The hub activator of SignalR resolves the hub from a scope of its own for every invocation.
        using var first = _serviceProvider.CreateScope();
        using var second = _serviceProvider.CreateScope();

        Assert.AreNotSame(
            first.ServiceProvider.GetRequiredService<MonitorHub>(),
            second.ServiceProvider.GetRequiredService<MonitorHub>());
        Assert.AreNotSame(
            first.ServiceProvider.GetRequiredService<MonitorHub>(),
            first.ServiceProvider.GetRequiredService<MonitorHub>());
    }

    [TestMethod()]
    public void AddMonitorSignalR_Default_UsesTheOpenIddictScheme()
    {
        var options = _serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MonitorSignalROptions>>().Value;

        Assert.AreEqual("OpenIddict.Validation.AspNetCore", options.AuthenticationScheme);
        Assert.AreEqual("tenant", options.TenantIdClaimType);
    }

    [TestMethod()]
    public void AddMonitorSignalR_Default_DoesNotSendDetailedErrors()
    {
        var hubOptions = _serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<HubOptions>>().Value;

        Assert.IsFalse(hubOptions.EnableDetailedErrors);
    }

    [TestMethod()]
    public void AddMonitorSignalR_Configured_AppliesTheOptions()
    {
        var services = new ServiceCollection();
        services.AddMonitorSignalR<object>(options =>
        {
            options.AuthenticationScheme = "Bearer";
            options.TenantIdClaimType = "tenant_id";
            options.EnableDetailedErrors = true;
        });
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MonitorSignalROptions>>().Value;
        var hubOptions = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<HubOptions>>().Value;

        Assert.AreEqual("Bearer", options.AuthenticationScheme);
        Assert.AreEqual("tenant_id", options.TenantIdClaimType);
        Assert.IsTrue(hubOptions.EnableDetailedErrors);
    }
}
