using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Services;
using ISynergy.Framework.UI.ViewModels;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Scenarios for the host bootstrap through the trim-safe <c>ConfigureServices</c> overload.
/// </summary>
public static class DependencyInjectionScenarios
{
    /// <summary>
    /// Returns the DI scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("DI: ConfigureServices without scanning builds a host", false, BuildsHostAsync);
        yield return new SmokeScenario("DI: ICommonServices resolves to the supplied implementation", false, CommonServicesResolveAsync);
        yield return new SmokeScenario("DI: INavigationService resolves to the library NavigationService", false, NavigationServiceResolvesAsync);
        yield return new SmokeScenario("DI: IDialogService resolves to the library DialogService", false, DialogServiceResolvesAsync);
        yield return new SmokeScenario("DI: SplashScreenViewModel resolves from the framework registrations", false, SplashScreenResolvesAsync);
    }

    private static Task<string> BuildsHostAsync()
    {
        using var host = SmokeHostFactory.Build();
        var resolved = SmokeAssert.NotNull(host.Services.GetService<IHost>(), "IHost");
        return Task.FromResult($"host={resolved.GetType().Name}");
    }

    private static Task<string> CommonServicesResolveAsync()
    {
        using var host = SmokeHostFactory.Build();
        var services = host.Services.GetRequiredService<ICommonServices>();
        SmokeAssert.Equal(typeof(SmokeCommonServices), services.GetType(), "ICommonServices implementation");
        return Task.FromResult(services.GetType().Name);
    }

    private static Task<string> NavigationServiceResolvesAsync()
    {
        using var host = SmokeHostFactory.Build();
        var navigation = host.Services.GetRequiredService<INavigationService>();
        SmokeAssert.Equal(typeof(NavigationService), navigation.GetType(), "INavigationService implementation");
        return Task.FromResult(navigation.GetType().Name);
    }

    private static Task<string> DialogServiceResolvesAsync()
    {
        using var host = SmokeHostFactory.Build();
        var dialog = host.Services.GetRequiredService<IDialogService>();
        SmokeAssert.Equal(typeof(DialogService), dialog.GetType(), "IDialogService implementation");
        return Task.FromResult(dialog.GetType().Name);
    }

    private static Task<string> SplashScreenResolvesAsync()
    {
        using var host = SmokeHostFactory.Build();
        var splash = host.Services.GetRequiredService<SplashScreenViewModel>();
        SmokeAssert.Equal(typeof(SplashScreenViewModel), splash.GetType(), "SplashScreenViewModel");
        return Task.FromResult(splash.GetType().Name);
    }
}
