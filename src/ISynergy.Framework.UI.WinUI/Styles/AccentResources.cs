using ISynergy.Framework.UI.Utilities;
using Windows.UI;

namespace ISynergy.Framework.UI.Styles;

/// <summary>
/// Calculates the colours of the WinUI resources that depend on the accent. It creates no WinUI objects, so it works without the WinUI runtime.
/// </summary>
internal static class AccentResources
{
    /// <summary>
    /// Text and glyphs that WinUI draws on an accent fill. It uses a fixed white in the light theme and a
    /// fixed black in the dark theme, which is not readable on every accent.
    /// </summary>
    private static readonly string[] s_onAccentFillKeys =
    [
        "AccentButtonForeground",
        "AccentButtonForegroundPointerOver",
        "CheckBoxCheckGlyphForegroundChecked",
        "CheckBoxCheckGlyphForegroundCheckedPointerOver",
        "CheckBoxCheckGlyphForegroundIndeterminate",
        "CheckBoxCheckGlyphForegroundIndeterminatePointerOver",
        "RadioButtonCheckGlyphFill",
        "RadioButtonCheckGlyphFillPointerOver",
        "RadioButtonCheckGlyphFillPressed",
        "ToggleSwitchKnobFillOn",
        "ToggleSwitchKnobFillOnPointerOver",
        "ToggleSwitchKnobFillOnPressed",
        "ToggleButtonForegroundChecked",
        "ToggleButtonForegroundCheckedPointerOver",
        "SplitButtonForegroundChecked",
        "SplitButtonForegroundCheckedPointerOver",
        "AppBarToggleButtonForegroundChecked",
        "AppBarToggleButtonForegroundCheckedPointerOver",
        "AppBarToggleButtonCheckGlyphForegroundChecked",
        "AppBarToggleButtonCheckGlyphForegroundCheckedPointerOver",
        "CommandBarFlyoutAppBarButtonForegroundChecked",
        "CommandBarFlyoutAppBarButtonForegroundCheckedPointerOver",
        "CalendarViewTodayForeground",
        "CalendarViewTodayBlackoutForeground",
        "CalendarViewTodaySelectedInnerBorderBrush",
        "GridViewItemCheckBrush",
        "ListViewItemCheckBrush",
        "InfoBadgeForeground",
        "PersonPictureEllipseBadgeForegroundThemeBrush",
        "SwipeItemPostThresholdExecuteForeground",
    ];

    /// <summary>
    /// Creates the accent resources of a theme that are colours. <c>Dark1</c>–<c>Dark3</c> are darker than the accent and
    /// <c>Light1</c>–<c>Light3</c> are lighter, in both themes: WinUI itself picks the shade that suits the theme.
    /// </summary>
    public static IReadOnlyDictionary<string, Color> CreateColors(Color accent, bool isDark)
    {
        var (red, green, blue) = ToFloats(accent);
        var colors = new Dictionary<string, Color> { ["SystemAccentColor"] = accent };

        for (var step = 1; step <= 3; step++)
        {
            colors[$"SystemAccentColorDark{step}"] = FromFloats(ThemeColorCalculator.CalculateDarkShade(red, green, blue, step));
            colors[$"SystemAccentColorLight{step}"] = FromFloats(ThemeColorCalculator.CalculateLightShade(red, green, blue, step));
        }

        // The selected row of the date and time flyouts takes a colour, not a brush.
        var onAccentFill = CalculateOnAccentFill(accent, isDark);
        colors["DatePickerFlyoutPresenterHighlightForegroundColor"] = onAccentFill;
        colors["TimePickerFlyoutPresenterHighlightForegroundColor"] = onAccentFill;

        return colors;
    }

    /// <summary>
    /// Creates the colours of the accent resources of a theme that are brushes.
    /// </summary>
    public static IReadOnlyDictionary<string, Color> CreateBrushColors(Color accent, bool isDark)
    {
        var (red, green, blue) = ToFloats(accent);
        var onAccentFill = CalculateOnAccentFill(accent, isDark);
        var colors = s_onAccentFillKeys.ToDictionary(key => key, _ => onAccentFill);

        colors["TextControlSelectionHighlightColor"] = FromFloats(ThemeColorCalculator.CalculateSelectionBackground(red, green, blue));
        colors["AppInkBrush"] = FromFloats(ThemeColorCalculator.CalculateOnColor(red, green, blue));

        return colors;
    }

    /// <summary>
    /// Chooses the text colour for a WinUI accent fill, which is <c>Light2</c> in the dark theme and <c>Dark1</c> in the light theme.
    /// </summary>
    private static Color CalculateOnAccentFill(Color accent, bool isDark)
    {
        var (red, green, blue) = ToFloats(accent);
        var fill = isDark
            ? ThemeColorCalculator.CalculateLightShade(red, green, blue, 2)
            : ThemeColorCalculator.CalculateDarkShade(red, green, blue, 1);

        return FromFloats(ThemeColorCalculator.CalculateOnColor(fill.Red, fill.Green, fill.Blue));
    }

    private static Color FromFloats((float Red, float Green, float Blue) color) =>
        Color.FromArgb(
            255,
            (byte)MathF.Round(color.Red * 255f),
            (byte)MathF.Round(color.Green * 255f),
            (byte)MathF.Round(color.Blue * 255f));

    private static (float Red, float Green, float Blue) ToFloats(Color color) =>
        (color.R / 255f, color.G / 255f, color.B / 255f);
}
