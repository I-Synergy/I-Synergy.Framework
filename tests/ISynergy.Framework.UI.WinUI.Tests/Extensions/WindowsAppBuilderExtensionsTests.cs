using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using ISynergy.Framework.Core.Options;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.UI.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.UI.WinUI.Extensions;

/// <summary>
/// The registrations are read from the service descriptors: resolving them would create WinUI objects.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
[RequiresUnreferencedCode("The assembly scanning overload of ConfigureServices is the subject of these tests.")]
public class WindowsAppBuilderExtensionsTests
{
    private static readonly string[] EnglishOnly = ["en"];
    private static readonly string[] EnglishDutchGerman = ["en", "nl", "de"];
    private static readonly string[] ThemeColors = ["#112233", "#445566"];

    private static HostApplicationBuilder CreateBuilder() => Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

    private static IHostApplicationBuilder ConfigureWithScanning(HostApplicationBuilder builder, Action<IHostApplicationBuilder> action, Func<System.Reflection.AssemblyName, bool> filter) =>
        builder.ConfigureServices<SmokeHostApplication, SmokeResources>()
            .UseContext<SmokeContext>()
            .UseCommonServices<SmokeCommonServices>()
            .UseExceptionHandler<SmokeExceptionHandlerService>()
            .UseSettings<SmokeSettingsService>()
            .RegisterTypes(
            action, typeof(WindowsAppBuilderExtensionsTests).Assembly, filter);

    [TestMethod]
    public void ConfigureServices_WithAssemblyScanning_ReturnsTheSameBuilder()
    {
        var builder = CreateBuilder();

        var result = ConfigureWithScanning(builder, _ => { }, _ => false);

        Assert.AreSame(builder, result);
    }

    [TestMethod]
    public void ConfigureServices_WithAssemblyScanning_InvokesTheActionWithTheBuilder()
    {
        var builder = CreateBuilder();
        IHostApplicationBuilder? received = null;

        ConfigureWithScanning(builder, b => received = b, _ => false);

        Assert.AreSame(builder, received);
    }

    [TestMethod]
    public void ConfigureServices_WithAssemblyScanning_RegistersTheFrameworkServices()
    {
        var builder = CreateBuilder();

        ConfigureWithScanning(builder, _ => { }, _ => false);

        Assert.AreEqual(typeof(SmokeContext), builder.Services.First(d => d.ServiceType == typeof(SmokeContext)).ImplementationType);
        Assert.AreEqual(typeof(SmokeCommonServices), builder.Services.First(d => d.ServiceType == typeof(SmokeCommonServices)).ImplementationType);
        Assert.AreEqual(typeof(SmokeExceptionHandlerService), builder.Services.First(d => d.ServiceType == typeof(IExceptionHandlerService)).ImplementationType);
        Assert.AreEqual(typeof(SmokeSettingsService), builder.Services.First(d => d.ServiceType == typeof(ISettingsService)).ImplementationType);
        Assert.Contains(d => d.ServiceType == typeof(IContext), builder.Services);
        Assert.Contains(d => d.ServiceType == typeof(ICommonServices), builder.Services);
    }

    [TestMethod]
    public void ConfigureServices_WithAssemblyScanning_RunsTheActionAfterTheFrameworkRegistrations()
    {
        var builder = CreateBuilder();
        var contextRegisteredBeforeAction = false;

        ConfigureWithScanning(
            builder,
            b => contextRegisteredBeforeAction = b.Services.Any(d => d.ServiceType == typeof(IContext)),
            _ => false);

        Assert.IsTrue(contextRegisteredBeforeAction);
    }

    [TestMethod]
    public void ConfigureServices_WithAssemblyScanning_RegistersTheViewModelsOfTheFrameworkAssemblies()
    {
        var builder = CreateBuilder();

        ConfigureWithScanning(builder, _ => { }, _ => false);

        Assert.Contains(d => d.ServiceType == typeof(ISynergy.Framework.UI.ViewModels.SplashScreenViewModel), builder.Services);
    }

    [TestMethod]
    public void ConfigureServices_WithoutAssemblyScanning_RegistersTheBuiltInViewsAndTheAction()
    {
        var builder = CreateBuilder();
        var invoked = false;

        builder.ConfigureServices<SmokeHostApplication, SmokeResources>()
            .UseContext<SmokeContext>()
            .UseCommonServices<SmokeCommonServices>()
            .UseExceptionHandler<SmokeExceptionHandlerService>()
            .UseSettings<SmokeSettingsService>()
            .RegisterTypes(_ => invoked = true);

        Assert.IsTrue(invoked);
        Assert.Contains(d => d.ServiceType == typeof(ISynergy.Framework.UI.SingleSelectionView), builder.Services);
        Assert.Contains(d => d.ServiceType == typeof(ISynergy.Framework.UI.MultipleSelectionView), builder.Services);
    }

    [TestMethod]
    public void ConfigureServices_ConfigurationHasClientApplicationOptions_BindsThemToTheOptions()
    {
        var builder = CreateBuilder();
        builder.Configuration["ClientApplicationOptions:ClientId"] = "id";
        builder.Configuration["ClientApplicationOptions:ClientSecret"] = "secret";
        builder.Configuration["ClientApplicationOptions:Endpoint"] = "https://example.test";
        ConfigureWithScanning(builder, _ => { }, _ => false);

        using var provider = builder.Services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ClientApplicationOptions>>().Value;

        Assert.AreEqual("id", options.ClientId);
        Assert.AreEqual("secret", options.ClientSecret);
        Assert.AreEqual("https://example.test", options.Endpoint);
    }

    [TestMethod]
    public void ConfigureServices_ConfigurationHasNoClientApplicationOptions_LeavesThemNull()
    {
        var builder = CreateBuilder();
        ConfigureWithScanning(builder, _ => { }, _ => false);

        using var provider = builder.Services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ClientApplicationOptions>>().Value;

        Assert.IsNull(options.ClientId);
        Assert.IsNull(options.ClientSecret);
        Assert.IsNull(options.Endpoint);
    }

    [TestMethod]
    [DataRow("true", true)]
    [DataRow("false", false)]
    [DataRow("not a boolean", false)]
    [DataRow(null, false)]
    public void ConfigureServices_ApplicationFeaturesCheckForUpdates_IsBoundFromConfiguration(string? configured, bool expected)
    {
        var builder = CreateBuilder();
        builder.Configuration["ApplicationFeatures:CheckForUpdatesInMicrosoftStore"] = configured;
        ConfigureWithScanning(builder, _ => { }, _ => false);

        using var provider = builder.Services.BuildServiceProvider();

        Assert.AreEqual(expected, provider.GetRequiredService<IOptions<ApplicationFeatures>>().Value.CheckForUpdatesInMicrosoftStore);
    }

    [TestMethod]
    public void ConfigureServices_WithoutSupportedCultures_FallsBackToEnglishOnly()
    {
        var builder = CreateBuilder();
        ConfigureWithScanning(builder, _ => { }, _ => false);

        using var provider = builder.Services.BuildServiceProvider();
        var cultures = provider.GetRequiredService<ISupportedCulturesService>().SupportedCultures;

        Assert.AreSequenceEqual(EnglishOnly, cultures.Select(c => c.Name));
    }

    [TestMethod]
    public void ConfigureSupportedCultures_Cultures_ReplacesTheFallbackAndKeepsEnglishFirst()
    {
        var builder = CreateBuilder();
        ConfigureWithScanning(builder, _ => { }, _ => false);

        var result = builder.ConfigureSupportedCultures(cultures => cultures.AddCulture("nl").AddCulture("de"));

        using var provider = builder.Services.BuildServiceProvider();
        var supported = provider.GetRequiredService<ISupportedCulturesService>().SupportedCultures;
        Assert.AreSame(builder, result);
        Assert.AreSequenceEqual(EnglishDutchGerman, supported.Select(c => c.Name));
    }

    [TestMethod]
    public void UseThemeColors_WithConfigure_AddsTheColorsToTheOptions()
    {
        var builder = CreateBuilder();

        var result = builder.UseThemeColors(colors => { colors.Add("#112233"); colors.Add("#445566"); });

        using var provider = builder.Services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ThemeColorOptions>>().Value;
        Assert.AreSame(builder, result);
        Assert.AreSequenceEqual(ThemeColors, options.AvailableColors);
    }

    [TestMethod]
    public void UseThemeColors_WithoutConfigure_LeavesTheOptionsEmpty()
    {
        var builder = CreateBuilder();

        builder.UseThemeColors();

        using var provider = builder.Services.BuildServiceProvider();
        Assert.IsEmpty(provider.GetRequiredService<IOptions<ThemeColorOptions>>().Value.AvailableColors);
    }
}
