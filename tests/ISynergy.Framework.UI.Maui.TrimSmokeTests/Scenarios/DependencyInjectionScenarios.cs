using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Services;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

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
        yield return new SmokeScenario("DI: ConfigureServices without scanning builds a service provider", false, BuildsProviderAsync);
        yield return new SmokeScenario("DI: ICommonServices resolves to the supplied implementation", false, CommonServicesResolveAsync);
        yield return new SmokeScenario("DI: INavigationService resolves to the library NavigationService", false, NavigationServiceResolvesAsync);
        yield return new SmokeScenario("DI: IDialogService resolves to the library DialogService", false, DialogServiceResolvesAsync);
        yield return new SmokeScenario("DI: IBusyService resolves to the core BusyService", false, BusyServiceResolvesAsync);
    }

    private static Task<string> BuildsProviderAsync()
    {
        var provider = SmokeHostFactory.Build();
        var common = SmokeAssert.NotNull(provider.GetService<ICommonServices>(), "ICommonServices");
        return Task.FromResult($"common={common.GetType().Name}");
    }

    private static Task<string> CommonServicesResolveAsync()
    {
        var provider = SmokeHostFactory.Build();
        var services = provider.GetRequiredService<ICommonServices>();
        SmokeAssert.Equal(typeof(SmokeCommonServices), services.GetType(), "ICommonServices implementation");
        return Task.FromResult(services.GetType().Name);
    }

    private static Task<string> NavigationServiceResolvesAsync()
    {
        var provider = SmokeHostFactory.Build();
        var navigation = provider.GetRequiredService<INavigationService>();
        SmokeAssert.Equal(typeof(NavigationService), navigation.GetType(), "INavigationService implementation");
        return Task.FromResult(navigation.GetType().Name);
    }

    private static Task<string> DialogServiceResolvesAsync()
    {
        var provider = SmokeHostFactory.Build();
        var dialog = provider.GetRequiredService<IDialogService>();
        SmokeAssert.Equal(typeof(DialogService), dialog.GetType(), "IDialogService implementation");
        return Task.FromResult(dialog.GetType().Name);
    }

    private static Task<string> BusyServiceResolvesAsync()
    {
        var provider = SmokeHostFactory.Build();
        var busy = provider.GetRequiredService<IBusyService>();
        SmokeAssert.Equal(typeof(BusyService), busy.GetType(), "IBusyService implementation");
        return Task.FromResult(busy.GetType().Name);
    }
}
