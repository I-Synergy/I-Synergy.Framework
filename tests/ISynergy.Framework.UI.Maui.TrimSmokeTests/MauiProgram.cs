using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Builds the trimmed smoke application. Uses the trim-safe <c>ConfigureServices</c> overload: no assembly scanning.
/// </summary>
public static class MauiProgram
{
    /// <summary>
    /// Creates the MAUI application for the current head.
    /// </summary>
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        builder
            .UseMauiAppForCurrentHead<TrimSmokeApp>()
            .ConfigureServices<TrimSmokeApp, SmokeResources>()
                .UseContext<SmokeContext>()
                .UseCommonServices<SmokeCommonServices>()
                .UseExceptionHandler<SmokeExceptionHandlerService>()
                .UseSettings<SmokeSettingsService>()
                .RegisterTypes(_ => { });

        return builder.Build();
    }
}
