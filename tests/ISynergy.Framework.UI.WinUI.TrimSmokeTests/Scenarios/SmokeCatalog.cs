namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// The complete list of shared scenarios, in the order they run.
/// </summary>
public static class SmokeCatalog
{
    /// <summary>
    /// Returns every scenario. Both the trimmed app and the JIT test project run this list.
    /// </summary>
    public static List<SmokeScenario> All() =>
    [
        .. DependencyInjectionScenarios.Scenarios(),
        .. ViewResolutionScenarios.Scenarios(),
        .. EnumScenarios.Scenarios(),
        .. LocalizationScenarios.Scenarios(),
        .. SplashScreenScenarios.Scenarios(),
        .. LiveViewScenarios.Scenarios(),
        .. ThemeScenarios.Scenarios(),
        .. PreferencesScenarios.Scenarios(),
        .. ObservableModelScenarios.Scenarios(),
    ];
}
