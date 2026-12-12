using ISynergy.Framework.UI.Hosting;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics;

namespace ISynergy.Framework.UI.WinUI.Hosting;

/// <summary>
/// The host builder is closed over a type that is never instantiated, so the builder is exercised without the WinUI runtime.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class WindowsAppSdkHostBuilderTests
{
    private static readonly string[] ExpectedBuildEvents = ["HostBuilding", "HostBuilt"];

    private sealed partial class Listener : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly List<IDisposable> _subscriptions = [];
        public List<string> Events { get; } = [];
        public List<object?> Payloads { get; } = [];

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == "Microsoft.Extensions.Hosting")
                _subscriptions.Add(value.Subscribe(this));
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            Events.Add(value.Key);
            Payloads.Add(value.Value);
        }

        public void OnError(Exception error) { }
        public void OnCompleted() { }
        public void Dispose() => _subscriptions.ForEach(s => s.Dispose());
    }

    [TestMethod]
    public void Constructor_RegistersTheApplicationAndTheHostServices()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        var registered = builder.Services.Select(d => d.ServiceType).ToList();

        CollectionAssert.IsSubsetOf(
            new[] { typeof(SmokeHostApplication), typeof(IHostEnvironment), typeof(IConfiguration), typeof(IHostApplicationLifetime), typeof(IHostLifetime) },
            registered);
    }

    [TestMethod]
    public void Constructor_SetsTheContentRootToTheBaseDirectory()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        Assert.AreEqual(AppContext.BaseDirectory, builder.Environment.ContentRootPath);
    }

    [TestMethod]
    public void Constructor_ExposesTheBuilderPartsOfTheHost()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        Assert.IsNotNull(builder.Environment);
        Assert.IsNotNull(builder.Logging);
        Assert.IsNotNull(builder.Metrics);
        Assert.AreSame(builder.Services, builder.Logging.Services);
        Assert.AreSame(builder.Services, builder.Metrics.Services);
    }

    [TestMethod]
    public void Constructor_NoEnvironmentVariable_UsesTheProductionEnvironment()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        var expected = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environments.Production;

        Assert.AreEqual(expected, builder.Environment.EnvironmentName);
    }

    [TestMethod]
    public void Configuration_ValueAdded_IsVisibleThroughTheBuiltHost()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();
        builder.Configuration["Section:Key"] = "value";

        var host = builder.BuildWithoutDiagnostics();

        Assert.AreEqual("value", host.Services.GetRequiredService<IConfiguration>()["Section:Key"]);
    }

    [TestMethod]
    public void Properties_StartsEmptyAndKeepsAddedValues()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();
        Assert.IsEmpty(builder.Properties);

        builder.Properties["key"] = "value";

        Assert.AreEqual("value", builder.Properties["key"]);
    }

    [TestMethod]
    public void BuildWithoutDiagnostics_ReturnsAHostThatResolvesItself()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        var host = builder.BuildWithoutDiagnostics();

        Assert.AreSame(host, host.Services.GetRequiredService<IHost>());
    }

    [TestMethod]
    public void BuildWithoutDiagnostics_CalledTwice_ThrowsInvalidOperationException()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();
        var host = builder.BuildWithoutDiagnostics();

        Assert.ThrowsExactly<InvalidOperationException>(() => builder.BuildWithoutDiagnostics());
    }

    [TestMethod]
    [RequiresUnreferencedCode("Build() scans assemblies by reflection.")]
    public void Build_CalledAfterBuildWithoutDiagnostics_ThrowsInvalidOperationException()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();
        var host = builder.BuildWithoutDiagnostics();

        Assert.ThrowsExactly<InvalidOperationException>(() => builder.Build());
    }

    [TestMethod]
    [RequiresUnreferencedCode("Build() scans assemblies by reflection.")]
    public void Build_WithoutListener_ReturnsAHost()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        var host = builder.Build();

        Assert.IsNotNull(host.Services.GetService<IHost>());
    }

    [TestMethod]
    [RequiresUnreferencedCode("Build() scans assemblies by reflection.")]
    public void Build_WithListener_WritesTheHostBuildingAndHostBuiltEvents()
    {
        using var listener = new Listener();
        using var subscription = DiagnosticListener.AllListeners.Subscribe(listener);
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        var host = builder.Build();

        Assert.AreSequenceEqual(ExpectedBuildEvents, listener.Events);
        Assert.AreSame(builder, listener.Payloads[0]);
        Assert.AreSame(host, listener.Payloads[1]);
    }

    [TestMethod]
    public void BuildWithoutDiagnostics_WithListener_WritesNoEvents()
    {
        using var listener = new Listener();
        using var subscription = DiagnosticListener.AllListeners.Subscribe(listener);
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        var host = builder.BuildWithoutDiagnostics();

        Assert.IsEmpty(listener.Events);
    }

    [TestMethod]
    public void ConfigureContainer_FactoryForServiceCollection_ReplacesTheDefaultFactory()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();
        var factory = new CountingFactory();

        builder.ConfigureContainer(factory);
        var host = builder.BuildWithoutDiagnostics();

        Assert.AreEqual(1, factory.CreatedProviders);
    }

    [TestMethod]
    public void ConfigureContainer_FactoryForAnotherContainer_IsIgnored()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();

        builder.ConfigureContainer(new OtherFactory());
        var host = builder.BuildWithoutDiagnostics();

        Assert.IsNotNull(host.Services.GetService<IHost>());
    }

    [TestMethod]
    public void BuildWithoutDiagnostics_FactoryReturnsNullProvider_ThrowsInvalidOperationException()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();
        builder.ConfigureContainer(new NullProviderFactory());

        Assert.ThrowsExactly<InvalidOperationException>(() => builder.BuildWithoutDiagnostics());
    }

    private sealed class CountingFactory : IServiceProviderFactory<IServiceCollection>
    {
        public int CreatedProviders { get; private set; }

        public IServiceCollection CreateBuilder(IServiceCollection services) => services;

        public IServiceProvider CreateServiceProvider(IServiceCollection containerBuilder)
        {
            CreatedProviders++;
            return containerBuilder.BuildServiceProvider();
        }
    }

    private sealed class NullProviderFactory : IServiceProviderFactory<IServiceCollection>
    {
        public IServiceCollection CreateBuilder(IServiceCollection services) => services;

        public IServiceProvider CreateServiceProvider(IServiceCollection containerBuilder) => null!;
    }

    private sealed class OtherFactory : IServiceProviderFactory<List<int>>
    {
        public List<int> CreateBuilder(IServiceCollection services) => [];

        public IServiceProvider CreateServiceProvider(List<int> containerBuilder) => throw new InvalidOperationException("Must not be used.");
    }
}
