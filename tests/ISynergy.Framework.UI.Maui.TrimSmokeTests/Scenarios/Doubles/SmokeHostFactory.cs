using ISynergy.Framework.UI.Extensions;
using Microsoft.Maui.Hosting;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// Builds a service provider through the trim-safe <c>ConfigureServices</c> overload (no assembly scanning). Every
/// scenario that needs DI calls this, so the bootstrap path is the same in the trimmed app and in the JIT test project.
/// </summary>
/// <remarks>
/// The provider is built from the builder's service collection, not with <c>MauiAppBuilder.Build()</c>: MAUI's core
/// initializer needs a running platform, and building a second application must not replace the running one. The
/// application type is only a type argument; it is never constructed here.
/// </remarks>
public static class SmokeHostFactory
{
    /// <summary>
    /// Builds a new service provider. Registers the framework's own views, windows and view models.
    /// </summary>
    public static IServiceProvider Build()
    {
        var builder = MauiApp.CreateBuilder();
        builder.Services.AddLogging();
        builder.ConfigureServices<SmokeHostApplication, SmokeResources>()
            .UseContext<SmokeContext>()
            .UseCommonServices<SmokeCommonServices>()
            .UseExceptionHandler<SmokeExceptionHandlerService>()
            .UseSettings<SmokeSettingsService>()
            .RegisterTypes(_ => { });
        return builder.Services.BuildServiceProvider();
    }
}
