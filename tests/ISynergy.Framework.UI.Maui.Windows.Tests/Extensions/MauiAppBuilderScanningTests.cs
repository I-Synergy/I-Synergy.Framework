using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.UI.Maui.Extensions;

// The overload that scans an assembly is the one applications use when they do not trim; the smoke tests cover the
// explicit overload, so this covers the scanning one.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class MauiAppBuilderScanningTests
{
    [TestMethod]
    [RequiresUnreferencedCode("Calls the assembly scanning overload of ConfigureServices.")]
    public void ConfigureServices_WithAssemblyScanning_ReturnsTheSameBuilderAndRunsTheAction() => WinUiTestHost.Run(() =>
    {
        var builder = MauiApp.CreateBuilder();
        MauiAppBuilder? received = null;

        var result = builder.ConfigureServices<SmokeHostApplication, SmokeResources>()
            .UseContext<SmokeContext>()
            .UseCommonServices<SmokeCommonServices>()
            .UseExceptionHandler<SmokeExceptionHandlerService>()
            .UseSettings<SmokeSettingsService>()
            .RegisterTypes(
            b => received = b,
            typeof(SmokeHostApplication).Assembly,
            _ => false);

        Assert.AreSame(builder, result);
        Assert.AreSame(builder, received);
    });

    [TestMethod]
    [RequiresUnreferencedCode("Calls the assembly scanning overload of ConfigureServices.")]
    public void ConfigureServices_WithAssemblyScanning_RegistersTheFrameworkServices() => WinUiTestHost.Run(() =>
    {
        var builder = MauiApp.CreateBuilder();
        builder.Services.AddLogging();

        builder.ConfigureServices<SmokeHostApplication, SmokeResources>()
            .UseContext<SmokeContext>()
            .UseCommonServices<SmokeCommonServices>()
            .UseExceptionHandler<SmokeExceptionHandlerService>()
            .UseSettings<SmokeSettingsService>()
            .RegisterTypes(
            _ => { },
            typeof(SmokeHostApplication).Assembly,
            _ => false);

        using var provider = builder.Services.BuildServiceProvider();
        Assert.IsInstanceOfType<SmokeCommonServices>(provider.GetRequiredService<ICommonServices>());
    });

    [TestMethod]
    [RequiresUnreferencedCode("Calls the assembly scanning overload of ConfigureServices.")]
    public void ConfigureServices_WithAssemblyScanning_ActionCanRegisterAdditionalServices() => WinUiTestHost.Run(() =>
    {
        var builder = MauiApp.CreateBuilder();
        builder.Services.AddLogging();

        builder.ConfigureServices<SmokeHostApplication, SmokeResources>()
            .UseContext<SmokeContext>()
            .UseCommonServices<SmokeCommonServices>()
            .UseExceptionHandler<SmokeExceptionHandlerService>()
            .UseSettings<SmokeSettingsService>()
            .RegisterTypes(
            b => b.Services.AddSingleton<MauiAppBuilderScanningTests>(),
            typeof(SmokeHostApplication).Assembly,
            _ => false);

        using var provider = builder.Services.BuildServiceProvider();
        Assert.IsNotNull(provider.GetService<MauiAppBuilderScanningTests>());
    });
}
