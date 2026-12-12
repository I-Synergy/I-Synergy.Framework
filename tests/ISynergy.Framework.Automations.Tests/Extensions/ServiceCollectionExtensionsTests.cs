using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.BackgroundServices;
using ISynergy.Framework.Automations.Extensions;
using ISynergy.Framework.Automations.Options;
using ISynergy.Framework.Automations.Services;
using ISynergy.Framework.Automations.Services.Executors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Automations.Tests.Extensions;

/// <summary>
/// Tests for <see cref="ServiceCollectionExtensions.AddAutomationServices"/>: option binding and service registration.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("AddAutomationServices binds options and scans for executors by reflection.")]
[RequiresDynamicCode("AddAutomationServices binds options and scans for executors by reflection.")]
public class ServiceCollectionExtensionsTests
{
    private static IConfiguration Configuration(IDictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static ServiceCollection Services(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(configuration);
        return services;
    }

    [TestMethod]
    public void AddAutomationServices_WithoutPrefix_BindsOptionsFromTheAutomationOptionsSection()
    {
        var configuration = Configuration(new Dictionary<string, string?>
        {
            ["AutomationOptions:DefaultTimeout"] = "00:00:30",
            ["AutomationOptions:DefaultRefreshRate"] = "00:00:05",
            ["AutomationOptions:DefaultQueueRefreshRate"] = "00:01:00",
        });
        var services = Services(configuration);

        services.AddAutomationServices(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AutomationOptions>>().Value;
        Assert.AreEqual(TimeSpan.FromSeconds(30), options.DefaultTimeout);
        Assert.AreEqual(TimeSpan.FromSeconds(5), options.DefaultRefreshRate);
        Assert.AreEqual(TimeSpan.FromMinutes(1), options.DefaultQueueRefreshRate);
    }

    [TestMethod]
    public void AddAutomationServices_WithPrefix_BindsOptionsFromThePrefixedSection()
    {
        var configuration = Configuration(new Dictionary<string, string?>
        {
            ["Tenant:AutomationOptions:DefaultTimeout"] = "00:00:45",
            ["AutomationOptions:DefaultTimeout"] = "00:00:10",
        });
        var services = Services(configuration);

        services.AddAutomationServices(configuration, "Tenant:");

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AutomationOptions>>().Value;
        Assert.AreEqual(TimeSpan.FromSeconds(45), options.DefaultTimeout);
    }

    [TestMethod]
    public void AddAutomationServices_Default_RegistersTheCoreServicesAsSingletons()
    {
        var configuration = Configuration(new Dictionary<string, string?>());
        var services = Services(configuration);

        services.AddAutomationServices(configuration);

        foreach (var serviceType in new[]
        {
            typeof(IAutomationService), typeof(IActionService), typeof(IActionQueueBuilder), typeof(IActionExecutorFactory),
            typeof(IStateTypeResolver), typeof(IOperatorStrategyFactory), typeof(IAutomationConditionValidator),
            typeof(ActionExecutorRegistry),
        })
        {
            var descriptor = services.LastOrDefault(d => d.ServiceType == serviceType);
            Assert.IsNotNull(descriptor, $"{serviceType.Name} is not registered.");
            Assert.AreEqual(ServiceLifetime.Singleton, descriptor.Lifetime, serviceType.Name);
        }
    }

    [TestMethod]
    public void AddAutomationServices_Default_RegistersTheActionExecutorsAsScoped()
    {
        var configuration = Configuration(new Dictionary<string, string?>());
        var services = Services(configuration);

        services.AddAutomationServices(configuration);

        Assert.AreEqual(typeof(CommandActionExecutor), services.Single(d => d.ServiceType == typeof(IActionExecutor<CommandAction>)).ImplementationType);
        Assert.AreEqual(typeof(DelayActionExecutor), services.Single(d => d.ServiceType == typeof(IActionExecutor<DelayAction>)).ImplementationType);
        Assert.AreEqual(typeof(AutomationActionExecutor), services.Single(d => d.ServiceType == typeof(IActionExecutor<AutomationAction>)).ImplementationType);
        Assert.IsTrue(services.Where(d => d.ServiceType.IsGenericType && d.ServiceType.GetGenericTypeDefinition() == typeof(IActionExecutor<>))
            .All(d => d.Lifetime == ServiceLifetime.Scoped));
    }

    [TestMethod]
    public void AddAutomationServices_Default_RegistersBothBackgroundServices()
    {
        var configuration = Configuration(new Dictionary<string, string?>());
        var services = Services(configuration);

        services.AddAutomationServices(configuration);

        var hosted = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
        Assert.HasCount(2, hosted);
        Assert.Contains(d => d.ImplementationType == typeof(ActionQueuingBackgroundService), hosted);
        Assert.Contains(d => d.ImplementationType == typeof(AutomationBackgroundService), hosted);
    }

    [TestMethod]
    public void AddAutomationServices_Default_RegistryResolvesAnExecutorForEachBuiltInAction()
    {
        var configuration = Configuration(new Dictionary<string, string?>());
        var services = Services(configuration);
        services.AddAutomationServices(configuration);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var registry = provider.GetRequiredService<ActionExecutorRegistry>();

        var executor = registry.Resolve(new DelayAction(Guid.NewGuid(), TimeSpan.FromSeconds(1)), scope.ServiceProvider);

        Assert.IsInstanceOfType<DelayActionExecutor>(executor);
    }

    [TestMethod]
    public void AddAutomationServices_ExistingRegistration_IsNotReplaced()
    {
        var configuration = Configuration(new Dictionary<string, string?>());
        var services = Services(configuration);
        var custom = new Moq.Mock<IAutomationService>().Object;
        services.AddSingleton(custom);

        services.AddAutomationServices(configuration);

        using var provider = services.BuildServiceProvider();
        Assert.AreSame(custom, provider.GetRequiredService<IAutomationService>());
    }

    [TestMethod]
    public void AddAutomationServices_WithPrefixWithoutSeparator_BindsTheSectionNamedWithTheSeparator()
    {
        var configuration = Configuration(new Dictionary<string, string?>
        {
            ["Tenant:AutomationOptions:DefaultTimeout"] = "00:00:45",
        });
        var services = Services(configuration);

        services.AddAutomationServices(configuration, "Tenant");

        using var provider = services.BuildServiceProvider();
        Assert.AreEqual(TimeSpan.FromSeconds(45), provider.GetRequiredService<IOptions<AutomationOptions>>().Value.DefaultTimeout);
    }

    [TestMethod]
    public void ActionExecutorFactory_ResolvesExecutorsFromValidatedRootProvider()
    {
        var configuration = Configuration(new Dictionary<string, string?>());
        var services = Services(configuration);
        services.AddAutomationServices(configuration);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var factory = provider.GetRequiredService<IActionExecutorFactory>();

        Assert.IsNotNull(factory.GetExecutor(new DelayAction(Guid.NewGuid(), TimeSpan.Zero)));
    }
}
