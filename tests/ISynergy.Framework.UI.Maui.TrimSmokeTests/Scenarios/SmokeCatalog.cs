namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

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
        .. ConverterScenarios.Scenarios(),
        .. ResourceUtilityScenarios.Scenarios(),
        .. LocalizationScenarios.Scenarios(),
        .. StyleScenarios.Scenarios(),
        .. LiveViewScenarios.Scenarios(),
        .. ThemeScenarios.Scenarios(),
        .. PreferencesScenarios.Scenarios(),
        .. SettingsScenarios.Scenarios(),
        .. ObservableModelScenarios.Scenarios(),
    ];
}
