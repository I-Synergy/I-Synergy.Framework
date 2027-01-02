using ISynergy.Framework.UI.Styles;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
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
        yield return new SmokeScenario("Theme: text and glyphs on the accent are readable in the light and dark theme", true, TextOnAccentIsReadableAsync);
    }

    private static Task<string> DynamicThemeGeneratesResourcesAsync()
    {
        var dictionary = new DynamicThemeResourceDictionary(Color.FromArgb(255, 0, 120, 212));
        SmokeAssert.True(dictionary.Count > 0, "DynamicThemeResourceDictionary has no resources");

        var key = dictionary.Keys.First();
        SmokeAssert.NotNull(dictionary[key], $"theme resource '{key}'");
        return Task.FromResult($"{dictionary.Count} resources, first key '{key}'");
    }

    private static Task<string> TextOnAccentIsReadableAsync()
    {
        var green = Color.FromArgb(255, 0x00, 0x97, 0x26);
        var yellow = Color.FromArgb(255, 0xFD, 0xE0, 0x47);

        AssertTheme(green, "Light", onFill: Colors.White, onAccent: Colors.White);
        AssertTheme(green, "Default", onFill: Colors.Black, onAccent: Colors.White);
        AssertTheme(yellow, "Light", onFill: Colors.Black, onAccent: Colors.Black);
        AssertTheme(yellow, "Default", onFill: Colors.Black, onAccent: Colors.Black);

        // Windows chooses the colours in high contrast, so that theme has to stay empty.
        var highContrast = (ResourceDictionary)new DynamicThemeResourceDictionary(green).ThemeDictionaries["HighContrast"];
        SmokeAssert.Equal(0, highContrast.Count, "high contrast resources");

        return Task.FromResult("checked a dark and a light accent in both themes");
    }

    private static void AssertTheme(Color accent, string themeName, Color onFill, Color onAccent)
    {
        var theme = (ResourceDictionary)new DynamicThemeResourceDictionary(accent).ThemeDictionaries[themeName];

        SmokeAssert.Equal(onFill, BrushColor("AccentButtonForeground"), $"{themeName}: accent button text on {accent}");
        SmokeAssert.Equal(onFill, BrushColor("CheckBoxCheckGlyphForegroundChecked"), $"{themeName}: check mark on {accent}");
        SmokeAssert.Equal(onFill, (Color)theme["TimePickerFlyoutPresenterHighlightForegroundColor"], $"{themeName}: selected time on {accent}");
        SmokeAssert.Equal(onAccent, BrushColor("AppInkBrush"), $"{themeName}: text on {accent}");

        Color BrushColor(string key) => ((SolidColorBrush)theme[key]).Color;
    }
}
