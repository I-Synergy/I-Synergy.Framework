using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Options;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Abstractions.Providers;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Blazor.Tests.Services;
using ISynergy.Framework.UI.Options;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace ISynergy.Framework.UI.Blazor.Tests.Extensions;

/// <summary>
/// Tests for the Blazor <c>ConfigureServices</c> and <c>ConfigureSupportedCultures</c> service collection extensions.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsTests
{
    private static readonly string[] ExpectedConfiguredCultures = ["en", "nl", "de"];
    private static readonly string[] ExpectedDefaultCultures = ["en"];

    public sealed class StubContext : IContext
    {
        public IProfile? Profile { get; set; }

        public TimeZoneInfo? TimeZone => null;

        public bool IsAuthenticated => false;

        public Dictionary<string, object> Properties { get; } = [];
    }

    public sealed class TestCommonServices : ICommonServices
    {
        public ILanguageService LanguageService => null!;

        public IInfoService InfoService => null!;

        public IBusyService BusyService => null!;

        public IMessengerService MessengerService => null!;

        public IExceptionHandlerService ExceptionHandlerService => null!;

        public void RestartApplication()
        {
        }

        public void QuitApplication()
        {
        }
    }

    public sealed class TestExceptionHandlerService : IExceptionHandlerService
    {
        public void HandleException(Exception exception)
        {
        }
    }

    public sealed class TestSettingsService : ISettingsService
    {
        public ILocalSettings LocalSettings => null!;

        public IRoamingSettings RoamingSettings => null!;

        public IGlobalSettings GlobalSettings => null!;

        public void ClearSettings()
        {
        }

        public void LoadLocalSettings()
        {
        }

        public bool SaveLocalSettings() => true;

        public Task LoadRoamingSettingsAsync() => Task.CompletedTask;

        public Task<bool> SaveRoamingSettingsAsync() => Task.FromResult(true);

        public Task<int> AddOrUpdateGlobalSettingsAsync(IGlobalSettings e, CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task LoadGlobalSettingsAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public T GetGlobalSetting<T>(string name, T defaultvalue)
            where T : IComparable<T> => defaultvalue;
    }

    private sealed class TestResource
    {
    }

    private static IConfiguration Configuration(IDictionary<string, string?>? values = null) =>
        new ConfigurationBuilder().AddInMemoryCollection(values ?? new Dictionary<string, string?>()).Build();

    private static ServiceCollection Configure(IConfiguration configuration, IInfoService? infoService = null, Action<IServiceCollection>? action = null)
    {
        var services = new ServiceCollection();

        services.ConfigureServices<TestResource>(configuration, infoService ?? new Mock<IInfoService>().Object)
            .UseContext<StubContext>().UseCommonServices<TestCommonServices>().UseExceptionHandler<TestExceptionHandlerService>().UseSettings<TestSettingsService>()
            .RegisterTypes(action ?? (_ => { }));

        return services;
    }

    private static ServiceDescriptor? Find<T>(IServiceCollection services) =>
        services.LastOrDefault(d => d.ServiceType == typeof(T));

    [TestMethod]
    public void ConfigureServices_Default_ReturnsTheSameServiceCollection()
    {
        var services = new ServiceCollection();

        var returned = services.ConfigureServices<TestResource>(Configuration(), new Mock<IInfoService>().Object)
            .UseContext<StubContext>().UseCommonServices<TestCommonServices>().UseExceptionHandler<TestExceptionHandlerService>().UseSettings<TestSettingsService>()
            .RegisterTypes(_ => { });

        Assert.AreSame(services, returned);
    }

    [TestMethod]
    public void ConfigureServices_Default_InvokesTheConfigurationActionOnceWithTheServices()
    {
        var invocations = new List<IServiceCollection>();

        var services = Configure(Configuration(), action: invocations.Add);

        Assert.HasCount(1, invocations);
        Assert.AreSame(services, invocations[0]);
    }

    [TestMethod]
    public void ConfigureServices_ActionRegistrationBeforeFramework_IsKeptByTheTryAddRegistrations()
    {
        var custom = new Mock<IBusyService>().Object;
        var services = new ServiceCollection();
        services.AddSingleton(custom);

        services.ConfigureServices<TestResource>(Configuration(), new Mock<IInfoService>().Object)
            .UseContext<StubContext>().UseCommonServices<TestCommonServices>().UseExceptionHandler<TestExceptionHandlerService>().UseSettings<TestSettingsService>()
            .RegisterTypes(_ => { });

        using var provider = services.BuildServiceProvider();
        Assert.AreSame(custom, provider.GetRequiredService<IBusyService>());
    }

    [TestMethod]
    public void ConfigureServices_StaticAssetService_ResolvesWithoutACacheStorageRegistration()
    {
        // Arrange
        var services = Configure(Configuration(), action: s =>
        {
            s.AddScoped(_ => new Mock<IDialogService>().Object);
            s.AddScoped(_ => new Mock<INavigationService>().Object);
            s.AddScoped(_ => new Mock<IApplicationLifecycleService>().Object);
            s.AddScoped<NavigationManager>(_ => new TestNavigationManager("https://app.example/", "https://app.example/"));
        });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        // Act
        var staticAssetService = scope.ServiceProvider.GetRequiredService<IStaticAssetService>();

        // Assert
        Assert.IsNotNull(staticAssetService);
    }

    [TestMethod]
    public void ConfigureServices_ApplicationServices_ResolvesTheFourServicesFromTheScope()
    {
        var dialogService = new Mock<IDialogService>().Object;
        var navigationService = new Mock<INavigationService>().Object;
        var lifecycleService = new Mock<IApplicationLifecycleService>().Object;

        var services = Configure(Configuration(), action: s =>
        {
            s.AddScoped(_ => dialogService);
            s.AddScoped(_ => navigationService);
            s.AddScoped(_ => lifecycleService);
        });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var applicationServices = scope.ServiceProvider.GetRequiredService<ApplicationServices>();

        Assert.IsInstanceOfType<TestSettingsService>(applicationServices.SettingsService);
        Assert.AreSame(dialogService, applicationServices.DialogService);
        Assert.AreSame(navigationService, applicationServices.NavigationService);
        Assert.AreSame(lifecycleService, applicationServices.LifecycleService);
    }

    [TestMethod]
    public void ConfigureServices_ClientApplicationSection_BindsClientApplicationOptions()
    {
        var services = Configure(Configuration(new Dictionary<string, string?>
        {
            ["ClientApplicationOptions:ClientId"] = "client-id",
            ["ClientApplicationOptions:ClientSecret"] = "client-secret",
            ["ClientApplicationOptions:Endpoint"] = "https://example.test/api",
        }));

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ClientApplicationOptions>>().Value;
        Assert.AreEqual("client-id", options.ClientId);
        Assert.AreEqual("client-secret", options.ClientSecret);
        Assert.AreEqual("https://example.test/api", options.Endpoint);
    }

    [TestMethod]
    public void ConfigureServices_AnalyticSection_BindsAnalyticOptions()
    {
        var services = Configure(Configuration(new Dictionary<string, string?>
        {
            ["AnalyticOptions:GoogleAnalyticsMeasurementId"] = "G-TEST",
            ["AnalyticOptions:MicrosoftClarityProjectId"] = "clarity-test",
        }));

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AnalyticOptions>>().Value;
        Assert.AreEqual("G-TEST", options.GoogleAnalyticsMeasurementId);
        Assert.AreEqual("clarity-test", options.MicrosoftClarityProjectId);
    }

    [TestMethod]
    public void ConfigureServices_NoOptionSections_LeavesTheOptionsUnset()
    {
        var services = Configure(Configuration());

        using var provider = services.BuildServiceProvider();
        Assert.IsNull(provider.GetRequiredService<IOptions<ClientApplicationOptions>>().Value.ClientId);
        Assert.IsNull(provider.GetRequiredService<IOptions<AnalyticOptions>>().Value.GoogleAnalyticsMeasurementId);
    }

    [TestMethod]
    public void ConfigureServices_Default_ResolvesTheSuppliedInfoService()
    {
        var infoService = new Mock<IInfoService>().Object;
        var services = Configure(Configuration(), infoService);

        using var provider = services.BuildServiceProvider();
        Assert.AreSame(infoService, provider.GetRequiredService<IInfoService>());
    }

    [TestMethod]
    public void ConfigureServices_Default_RegistersTheApplicationTypesWithTheirLifetimes()
    {
        var services = Configure(Configuration());

        Assert.AreEqual(typeof(TestCommonServices), services.Single(d => d.ServiceType == typeof(TestCommonServices)).ImplementationType);
        Assert.AreEqual(ServiceLifetime.Scoped, Find<ICommonServices>(services)?.Lifetime);
        Assert.AreEqual(ServiceLifetime.Scoped, Find<IExceptionHandlerService>(services)?.Lifetime);
        Assert.AreEqual(typeof(TestExceptionHandlerService), Find<IExceptionHandlerService>(services)?.ImplementationType);
        Assert.AreEqual(ServiceLifetime.Scoped, Find<ISettingsService>(services)?.Lifetime);
        Assert.AreEqual(typeof(TestSettingsService), Find<ISettingsService>(services)?.ImplementationType);
        Assert.AreEqual(ServiceLifetime.Scoped, Find<IContext>(services)?.Lifetime);
        Assert.AreEqual(ServiceLifetime.Scoped, Find<IMessengerService>(services)?.Lifetime);
        Assert.AreEqual(ServiceLifetime.Scoped, Find<IBusyService>(services)?.Lifetime);
        Assert.AreEqual(ServiceLifetime.Singleton, Find<IFormFactorService>(services)?.Lifetime);
        Assert.AreEqual(ServiceLifetime.Scoped, Find<IThemeService>(services)?.Lifetime);
    }

    [TestMethod]
    public void ConfigureServices_TwoScopes_DoNotShareMessagesOrState()
    {
        var services = Configure(Configuration());
        services.AddLogging();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        var received = new List<string>();

        first.ServiceProvider.GetRequiredService<IMessengerService>().Register<string>(this, received.Add);
        second.ServiceProvider.GetRequiredService<IMessengerService>().Send("second");
        first.ServiceProvider.GetRequiredService<IMessengerService>().Send("first");

        Assert.AreEqual("first", Assert.ContainsSingle(received));

        foreach (var type in new[] { typeof(IBusyService), typeof(RequestCancellationService), typeof(ICommonServices), typeof(IExceptionHandlerService) })
        {
            Assert.AreNotSame(first.ServiceProvider.GetRequiredService(type), second.ServiceProvider.GetRequiredService(type), type.Name);
            Assert.AreSame(first.ServiceProvider.GetRequiredService(type), first.ServiceProvider.GetRequiredService(type), type.Name);
        }
    }

    [TestMethod]
    public void ConfigureServices_Default_ResolvesTheSettingsAbstractionsFromTheSettingsService()
    {
        var local = new Mock<ILocalSettings>().Object;
        var services = Configure(Configuration());
        services.AddScoped<ISettingsService>(_ => Mock.Of<ISettingsService>(s => s.LocalSettings == local));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.AreSame(local, scope.ServiceProvider.GetRequiredService<ILocalSettings>());
    }

    [TestMethod]
    public void ConfigureServices_Default_RegistersTheFrameworkViewModels()
    {
        var services = Configure(Configuration());

        Assert.Contains(d => d.ServiceType.Name == "BladeHostViewModel", services);
        Assert.Contains(d => d.ServiceType.Name == "NoteViewModel", services);
        Assert.Contains(d => d.ServiceType.Name == "LoadingViewModel", services);
    }

    [TestMethod]
    [RequiresUnreferencedCode("The assembly scanning overload of ConfigureServices is the subject of this test.")]
    public void ConfigureServices_WithAssemblyScan_RegistersViewModelsFoundInTheAssembly()
    {
        var services = new ServiceCollection();
        var assembly = typeof(ServiceCollectionExtensionsTests).Assembly;

        services.ConfigureServices<TestResource>(Configuration(), new Mock<IInfoService>().Object)
            .UseContext<StubContext>().UseCommonServices<TestCommonServices>().UseExceptionHandler<TestExceptionHandlerService>().UseSettings<TestSettingsService>()
            .RegisterTypes(_ => { }, assembly, name => name.Name == assembly.GetName().Name);

        Assert.Contains(d => d.ServiceType == typeof(ScannedViewModel), services);
        Assert.Contains(d => d.ServiceType.Name == "BladeHostViewModel", services);
    }

    [TestMethod]
    [RequiresUnreferencedCode("The assembly scanning overload of ConfigureServices is the subject of this test.")]
    public void ConfigureServices_WithAssemblyScan_InvokesTheConfigurationAction()
    {
        var services = new ServiceCollection();
        var invoked = false;

        services.ConfigureServices<TestResource>(Configuration(), new Mock<IInfoService>().Object)
            .UseContext<StubContext>().UseCommonServices<TestCommonServices>().UseExceptionHandler<TestExceptionHandlerService>().UseSettings<TestSettingsService>()
            .RegisterTypes(_ => invoked = true, typeof(ServiceCollectionExtensionsTests).Assembly, _ => false);

        Assert.IsTrue(invoked);
    }

    [TestMethod]
    public void ConfigureSupportedCultures_Cultures_ReplacesTheSupportedCulturesWithEnglishFirst()
    {
        var services = Configure(Configuration());

        var returned = services.ConfigureSupportedCultures(CultureInfo.GetCultureInfo("nl"), CultureInfo.GetCultureInfo("de"));

        Assert.AreSame(services, returned);
        using var provider = services.BuildServiceProvider();
        var cultures = provider.GetRequiredService<ISupportedCulturesService>().SupportedCultures;
        Assert.AreSequenceEqual(ExpectedConfiguredCultures, cultures.Select(c => c.TwoLetterISOLanguageName));
    }

    [TestMethod]
    public void ConfigureServices_Default_SupportsOnlyTheDefaultCultureUntilConfigured()
    {
        var services = Configure(Configuration());

        using var provider = services.BuildServiceProvider();
        var cultures = provider.GetRequiredService<ISupportedCulturesService>().SupportedCultures;
        Assert.AreSequenceEqual(ExpectedDefaultCultures, cultures.Select(c => c.TwoLetterISOLanguageName));
    }
}
