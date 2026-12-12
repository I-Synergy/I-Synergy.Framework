using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Hosting;
using Microsoft.Extensions.Hosting;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// Builds the host through the trim-safe <c>ConfigureServices</c> overload (no assembly scanning) and
/// <c>BuildWithoutDiagnostics</c>. Every scenario that needs DI calls this, so the bootstrap path is the same in
/// the trimmed app and in the JIT test project.
/// </summary>
public static class SmokeHostFactory
{
    /// <summary>
    /// Builds a new host. The host is not started.
    /// </summary>
    public static IHost Build()
    {
        var builder = new WindowsAppSdkHostBuilder<SmokeHostApplication>();
        builder.ConfigureServices<SmokeHostApplication, SmokeResources>()
            .UseContext<SmokeContext>()
            .UseCommonServices<SmokeCommonServices>()
            .UseExceptionHandler<SmokeExceptionHandlerService>()
            .UseSettings<SmokeSettingsService>()
            .RegisterTypes(_ => { });
        return builder.BuildWithoutDiagnostics();
    }
}
