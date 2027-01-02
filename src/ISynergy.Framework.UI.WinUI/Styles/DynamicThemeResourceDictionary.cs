using ISynergy.Framework.UI.Abstractions.Styles;
using ISynergy.Framework.UI.Utilities;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ISynergy.Framework.UI.Styles;

public sealed partial class DynamicThemeResourceDictionary : ResourceDictionary, IThemeResourceDictionary
{
    public DynamicThemeResourceDictionary(Color primary)
    {
        var (primaryRed, primaryGreen, primaryBlue) = ToFloats(primary);

        var secondary = FromFloats(ThemeColorCalculator.CalculateSecondary(primaryRed, primaryGreen, primaryBlue));
        var tertiary = FromFloats(ThemeColorCalculator.CalculateTertiary(primaryRed, primaryGreen, primaryBlue));
        var grays = ThemeColorCalculator.CalculateTintedGrays(primaryRed, primaryGreen, primaryBlue);

        // Root-level TintedGray colors and brushes (theme-invariant)
        foreach (var (key, (red, green, blue)) in grays)
        {
            this[$"TintedGray{key}"] = FromFloats(red, green, blue);
            this[$"TintedGray{key}Brush"] = new SolidColorBrush(FromFloats(red, green, blue));
        }

        // Root-level Primary/Secondary/Tertiary
        this["Primary"] = primary;
        this["Secondary"] = secondary;
        this["Tertiary"] = tertiary;
        this["PrimaryBrush"] = new SolidColorBrush(primary);
        this["SecondaryBrush"] = new SolidColorBrush(secondary);
        this["TertiaryBrush"] = new SolidColorBrush(tertiary);
        this["SystemAccentBrush"] = new SolidColorBrush(primary);

        // ThemeDictionaries
        ThemeDictionaries["Default"] = BuildDefaultTheme(primary, grays, isDark: true);
        ThemeDictionaries["Light"] = BuildDefaultTheme(primary, grays, isDark: false);
        ThemeDictionaries["HighContrast"] = new ResourceDictionary();
    }

    private static Color FromFloats(float red, float green, float blue) =>
        Color.FromArgb(255,
            (byte)MathF.Round(red * 255f),
            (byte)MathF.Round(green * 255f),
            (byte)MathF.Round(blue * 255f));

    private static Color FromFloats((float Red, float Green, float Blue) t) =>
        FromFloats(t.Red, t.Green, t.Blue);

    private static (float Red, float Green, float Blue) ToFloats(Color color) =>
        (color.R / 255f, color.G / 255f, color.B / 255f);

    private static ResourceDictionary BuildDefaultTheme(
        Color accent,
        IReadOnlyDictionary<string, (float Red, float Green, float Blue)> grays,
        bool isDark)
    {
        // ColorPaletteResources for WinUI native controls
        var palette = isDark
            ? CreateDarkPalette(accent)
            : CreateLightPalette(accent);

        // Inner ResourceDictionary with system accent color overrides and semantic brushes
        var inner = BuildInnerThemeDictionary(accent, grays, isDark);

        var theme = new ResourceDictionary();
        theme.MergedDictionaries.Add(palette);
        theme.MergedDictionaries.Add(inner);
        return theme;
    }

    /// <summary>
    /// Populates the inner theme dictionary with accent overrides and the semantic/tinted brush palette.
    /// </summary>
    private static ResourceDictionary BuildInnerThemeDictionary(
        Color accent,
        IReadOnlyDictionary<string, (float Red, float Green, float Blue)> grays,
        bool isDark)
    {
        Color GrayColor(string key) { var (red, green, blue) = grays[key]; return FromFloats(red, green, blue); }

        var inner = new ResourceDictionary();
        foreach (var (key, color) in AccentResources.CreateColors(accent, isDark))
            inner[key] = color;
        foreach (var (key, color) in AccentResources.CreateBrushColors(accent, isDark))
            inner[key] = new SolidColorBrush(color);

        inner["RegionColor"] = isDark ? Color.FromArgb(255, 0, 0, 0) : Color.FromArgb(255, 255, 255, 255);
        inner["RegionBrush"] = new SolidColorBrush(isDark ? Color.FromArgb(255, 0, 0, 0) : Color.FromArgb(255, 255, 255, 255));
        AddTintedBrushes(inner, isDark, GrayColor);
        AddAppDesignTokens(inner, accent, isDark);

        return inner;
    }

    /// <summary>
    /// Adds the semantically tinted brushes derived from the gray palette.
    /// </summary>
    private static void AddTintedBrushes(ResourceDictionary inner, bool isDark, Func<string, Color> grayColor)
    {
        // Semantic tinted brushes (dark: uses dark grays, light: uses light grays)
        inner["TintedBackgroundBrush"] = new SolidColorBrush(isDark ? grayColor("950") : grayColor("000"));
        inner["TintedSurfaceBrush"] = new SolidColorBrush(isDark ? grayColor("900") : grayColor("100"));
        inner["TintedControlBrush"] = new SolidColorBrush(isDark ? grayColor("900") : grayColor("100"));
        inner["TintedHoverBrush"] = new SolidColorBrush(isDark ? grayColor("850") : grayColor("150"));
        inner["TintedDisabledBrush"] = new SolidColorBrush(isDark ? grayColor("600") : grayColor("200"));
        inner["TintedBorderBrush"] = new SolidColorBrush(isDark ? grayColor("600") : grayColor("200"));
        inner["TintedSecondaryBrush"] = new SolidColorBrush(isDark ? grayColor("500") : grayColor("300"));
    }

    /// <summary>
    /// Adds the shared sample design tokens (matching Sample.Maui).
    /// </summary>
    private static void AddAppDesignTokens(ResourceDictionary inner, Color accent, bool isDark)
    {
        inner["AppBackgroundBrush"] = inner["TintedBackgroundBrush"];
        inner["AppSurfaceBrush"] = inner["TintedSurfaceBrush"];
        inner["AppSurface2Brush"] = new SolidColorBrush(isDark
            ? Color.FromArgb(255, 0x1C, 0x2A, 0x25)
            : Color.FromArgb(255, 0xE8, 0xED, 0xE9));
        inner["AppControlBrush"] = inner["TintedControlBrush"];
        inner["AppBorderBrush"] = inner["TintedBorderBrush"];
        inner["AppTextBrush"] = new SolidColorBrush(isDark
            ? Color.FromArgb(255, 0xEE, 0xF1, 0xEA)
            : Color.FromArgb(255, 0x14, 0x21, 0x1E));
        inner["AppMutedBrush"] = new SolidColorBrush(isDark
            ? Color.FromArgb(255, 0x9C, 0xB0, 0xA8)
            : Color.FromArgb(255, 0x55, 0x66, 0x5F));
        inner["AppAccentBrush"] = new SolidColorBrush(accent);
    }

    private static ColorPaletteResources CreateDarkPalette(Color accent) => new()
    {
        Accent = accent,
        AltHigh = Color.FromArgb(255, 0, 0, 0),
        AltLow = Color.FromArgb(255, 0, 0, 0),
        AltMedium = Color.FromArgb(255, 0, 0, 0),
        AltMediumHigh = Color.FromArgb(255, 0, 0, 0),
        AltMediumLow = Color.FromArgb(255, 0, 0, 0),
        BaseHigh = Color.FromArgb(255, 255, 255, 255),
        BaseLow = Color.FromArgb(255, 51, 51, 51),
        BaseMedium = Color.FromArgb(255, 154, 154, 154),
        BaseMediumHigh = Color.FromArgb(255, 180, 180, 180),
        BaseMediumLow = Color.FromArgb(255, 103, 103, 103),
        ChromeAltLow = Color.FromArgb(255, 180, 180, 180),
        ChromeBlackHigh = Color.FromArgb(255, 0, 0, 0),
        ChromeBlackLow = Color.FromArgb(255, 180, 180, 180),
        ChromeBlackMedium = Color.FromArgb(255, 0, 0, 0),
        ChromeBlackMediumLow = Color.FromArgb(255, 0, 0, 0),
        ChromeDisabledHigh = Color.FromArgb(255, 51, 51, 51),
        ChromeDisabledLow = Color.FromArgb(255, 154, 154, 154),
        ChromeGray = Color.FromArgb(255, 128, 128, 128),
        ChromeHigh = Color.FromArgb(255, 128, 128, 128),
        ChromeLow = Color.FromArgb(255, 21, 21, 21),
        ChromeMedium = Color.FromArgb(255, 29, 29, 29),
        ChromeMediumLow = Color.FromArgb(255, 44, 44, 44),
        ChromeWhite = Color.FromArgb(255, 255, 255, 255),
        ListLow = Color.FromArgb(255, 29, 29, 29),
        ListMedium = Color.FromArgb(255, 51, 51, 51),
    };

    private static ColorPaletteResources CreateLightPalette(Color accent) => new()
    {
        Accent = accent,
        AltHigh = Color.FromArgb(255, 255, 255, 255),
        AltLow = Color.FromArgb(255, 255, 255, 255),
        AltMedium = Color.FromArgb(255, 255, 255, 255),
        AltMediumHigh = Color.FromArgb(255, 255, 255, 255),
        AltMediumLow = Color.FromArgb(255, 255, 255, 255),
        BaseHigh = Color.FromArgb(255, 0, 0, 0),
        BaseLow = Color.FromArgb(255, 204, 204, 204),
        BaseMedium = Color.FromArgb(255, 137, 137, 137),
        BaseMediumHigh = Color.FromArgb(255, 93, 93, 93),
        BaseMediumLow = Color.FromArgb(255, 115, 115, 115),
        ChromeAltLow = Color.FromArgb(255, 93, 93, 93),
        ChromeBlackHigh = Color.FromArgb(255, 0, 0, 0),
        ChromeBlackLow = Color.FromArgb(255, 204, 204, 204),
        ChromeBlackMedium = Color.FromArgb(255, 93, 93, 93),
        ChromeBlackMediumLow = Color.FromArgb(255, 137, 137, 137),
        ChromeDisabledHigh = Color.FromArgb(255, 204, 204, 204),
        ChromeDisabledLow = Color.FromArgb(255, 137, 137, 137),
        ChromeGray = Color.FromArgb(255, 115, 115, 115),
        ChromeHigh = Color.FromArgb(255, 204, 204, 204),
        ChromeLow = Color.FromArgb(255, 236, 236, 236),
        ChromeMedium = Color.FromArgb(255, 230, 230, 230),
        ChromeMediumLow = Color.FromArgb(255, 236, 236, 236),
        ChromeWhite = Color.FromArgb(255, 255, 255, 255),
        ListLow = Color.FromArgb(255, 230, 230, 230),
        ListMedium = Color.FromArgb(255, 204, 204, 204),
    };
}
