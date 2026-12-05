using ISynergy.Framework.UI.Styles;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Windows.UI;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Scenarios for the library's theme resources, which are generated at run time from a primary colour.
/// </summary>
public static class ThemeScenarios
{
    /// <summary>
    /// Returns the theme scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Theme: DynamicThemeResourceDictionary generates theme resources from a primary colour", true, DynamicThemeGeneratesResourcesAsync);
    }

    private static Task<string> DynamicThemeGeneratesResourcesAsync()
    {
        var dictionary = new DynamicThemeResourceDictionary(Color.FromArgb(255, 0, 120, 212));
        SmokeAssert.True(dictionary.Count > 0, "DynamicThemeResourceDictionary has no resources");

        var key = dictionary.Keys.First();
        SmokeAssert.NotNull(dictionary[key], $"theme resource '{key}'");
        return Task.FromResult($"{dictionary.Count} resources, first key '{key}'");
    }
}
