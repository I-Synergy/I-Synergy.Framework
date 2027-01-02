using ISynergy.Framework.UI.Utilities;
using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NativeColor = Windows.UI.Color;
using NativeResourceDictionary = Microsoft.UI.Xaml.ResourceDictionary;
using NativeSolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;

namespace ISynergy.Framework.UI.Maui.Platforms.Windows.Extensions;

/// <summary>
/// Overrides the WinUI system accent on native controls so focus borders, selection indicators and
/// accent fills use MAUI's <c>Application.AccentColor</c>.
/// </summary>
/// <remarks>
/// Two mechanisms keep controls that are already on screen in sync with a new accent:
/// <list type="bullet">
/// <item>Focus borders and selection indicators share one brush, whose colour is changed in place.</item>
/// <item>The accent shades live in native theme dictionaries; WinUI reads them again after a theme refresh of the windows.</item>
/// </list>
/// The high contrast theme keeps the system colours for the accent shades.
/// </remarks>
public static class ControlAccentStyler
{
    private const string AccentStylerCategory = "AccentStyler";
    private const string LightTheme = "Light";
    private const string DarkTheme = "Default";
    private const string HighContrastTheme = "HighContrast";

    private static bool _registered;
    private static NativeSolidColorBrush? _accentBrush;
    private static NativeSolidColorBrush? _selectionBrush;
    private static NativeColor? _appliedAccent;
    private static NativeResourceDictionary? _accentResources;

    /// <summary>Selection indicators, drawn in the accent colour itself.</summary>
    private static readonly string[] s_accentKeys =
    [
        // CollectionView selection indicators
        "ListViewItemSelectionIndicatorBrush",
        "ListViewItemSelectionIndicatorPointerOverBrush",
        "ListViewItemSelectionIndicatorPressedBrush",
        "ListViewItemCheckBoxSelectedBrush",
        "ListViewItemCheckBoxSelectedPointerOverBrush",
        "ListViewItemCheckBoxSelectedPressedBrush",
        "GridViewItemSelectedBorderBrush",
        "GridViewItemSelectedPointerOverBorderBrush",
        "GridViewItemSelectedPressedBorderBrush",
        "GridViewItemCheckBoxSelectedBrush",
        "GridViewItemCheckBoxSelectedPointerOverBrush",
        "GridViewItemCheckBoxSelectedPressedBrush",

        // Shell flyout / NavigationView selection indicator
        "NavigationViewSelectionIndicatorForeground",
    ];

    /// <summary>
    /// Text and glyphs that WinUI draws on an accent fill. It uses a fixed white in the light theme and a
    /// fixed black in the dark theme, which is not readable on every accent.
    /// </summary>
    private static readonly string[] s_onAccentKeys =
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
        "CalendarViewTodayForeground",
        "CalendarViewTodayBlackoutForeground",
        "CalendarViewTodaySelectedInnerBorderBrush",
    ];

    /// <summary>
    /// The same text colour as <see cref="s_onAccentKeys"/>, for the selected row of the date and time flyouts.
    /// Their template takes a colour here, not a brush.
    /// </summary>
    private static readonly string[] s_onAccentColorKeys =
    [
        "DatePickerFlyoutPresenterHighlightForegroundColor",
        "TimePickerFlyoutPresenterHighlightForegroundColor",
    ];

    /// <summary>
    /// Applies the current <c>Application.AccentColor</c> to the native controls, those on screen included.
    /// The first call also registers the handler mappings. Call it on the UI thread after every accent change.
    /// </summary>
    public static void Register()
    {
        if (Microsoft.Maui.Controls.Application.AccentColor is not { } accent)
            return;

        UpdateAccent(ToNative(accent.Red, accent.Green, accent.Blue));
        RegisterMappings();
    }

    private static void RegisterMappings()
    {
        if (_registered)
            return;

        _registered = true;

        // Entry / Editor → TextBox
        EntryHandler.Mapper.AppendToMapping(
            AccentStylerCategory,
            (handler, view) => ApplyTextControlAccent(handler.PlatformView));
        EditorHandler.Mapper.AppendToMapping(
            AccentStylerCategory,
            (handler, view) => ApplyTextControlAccent(handler.PlatformView));

        // SearchBar → AutoSuggestBox. Its inner TextBox finds the resources through its parent.
        SearchBarHandler.Mapper.AppendToMapping(
            AccentStylerCategory,
            (handler, view) => ApplyTextControlAccent(handler.PlatformView));

        // Picker → ComboBox
        PickerHandler.Mapper.AppendToMapping(
            AccentStylerCategory,
            (handler, view) => ApplyComboBoxAccent(handler.PlatformView));

        // DatePicker → CalendarDatePicker
        DatePickerHandler.Mapper.AppendToMapping(
            AccentStylerCategory,
            (handler, view) => ApplyFocusVisualAccent(handler.PlatformView));

        // TimePicker → TimePicker, in which a button inside the template takes the focus
        TimePickerHandler.Mapper.AppendToMapping(
            AccentStylerCategory,
            (handler, view) => ApplyTimePickerAccent(handler.PlatformView));
    }

    /// <summary>
    /// Gives a text control the accent colour as its focus underline.
    /// </summary>
    internal static void ApplyTextControlAccent(FrameworkElement? element)
    {
        if (element is null || _accentBrush is null)
            return;

        element.Resources["TextControlBorderBrushFocused"] = _accentBrush;
        element.Resources["TextControlBorderThemeThicknessFocused"] =
            new Microsoft.UI.Xaml.Thickness(0, 0, 0, 2);

        // MAUI's own text box does not read the theme resource, so it needs the brush itself.
        if (element is TextBox textBox && _selectionBrush is not null)
            textBox.SelectionHighlightColor = _selectionBrush;
    }

    /// <summary>
    /// Gives a drop-down list the accent colour as its focus outline and selection pill.
    /// </summary>
    internal static void ApplyComboBoxAccent(ComboBox? comboBox)
    {
        if (comboBox is null || _accentBrush is null)
            return;

        comboBox.Resources["ComboBoxBackgroundBorderBrushFocused"] = _accentBrush;
        comboBox.Resources["ComboBoxItemPillFillBrush"] = _accentBrush;
    }

    /// <summary>
    /// Gives a control without a focus border of its own the accent colour as its system focus outline.
    /// </summary>
    internal static void ApplyFocusVisualAccent(FrameworkElement? element)
    {
        if (element is null || _accentBrush is null)
            return;

        element.FocusVisualPrimaryBrush = _accentBrush;
    }

    private static void ApplyTimePickerAccent(Microsoft.UI.Xaml.Controls.TimePicker? timePicker)
    {
        if (timePicker is null)
            return;

        // The mapping runs more than once per control, so never subscribe twice.
        timePicker.Loaded -= OnTimePickerLoaded;
        timePicker.Loaded += OnTimePickerLoaded;

        if (timePicker.IsLoaded)
            ApplyInnerButtonAccent(timePicker);
    }

    private static void OnTimePickerLoaded(object sender, RoutedEventArgs e) =>
        ApplyInnerButtonAccent((DependencyObject)sender);

    /// <summary>
    /// Gives the first button inside an element the accent colour as its system focus outline.
    /// </summary>
    internal static void ApplyInnerButtonAccent(DependencyObject parent) =>
        ApplyFocusVisualAccent(FindFirstDescendant<Microsoft.UI.Xaml.Controls.Button>(parent));

    private static T? FindFirstDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                return match;

            var result = FindFirstDescendant<T>(child);
            if (result is not null)
                return result;
        }
        return null;
    }

    private static void UpdateAccent(NativeColor accent)
    {
        // ApplyTheme also runs for a light/dark switch. Both themes are in the dictionary already.
        if (accent.Equals(_appliedAccent))
            return;

        if (Microsoft.UI.Xaml.Application.Current is not { } application)
            return;

        _accentBrush ??= new NativeSolidColorBrush();
        _accentBrush.Color = accent;
        _selectionBrush ??= new NativeSolidColorBrush();
        _selectionBrush.Color = CalculateSelectionColor(accent);

        // Added last, so it wins from the control resources and from the previous accent.
        var resources = CreateAccentResources(accent, _accentBrush, _selectionBrush);
        application.Resources.MergedDictionaries.Add(resources);

        if (_accentResources is not null)
            application.Resources.MergedDictionaries.Remove(_accentResources);

        _accentResources = resources;
        _appliedAccent = accent;

        RefreshWindows();
    }

    /// <summary>
    /// Builds the native accent resources. WinUI fills with <c>Dark1</c> in the light theme and with
    /// <c>Light2</c> in the dark theme, so the colour on top of the fill is chosen per theme.
    /// </summary>
    private static NativeResourceDictionary CreateAccentResources(
        NativeColor accent,
        NativeSolidColorBrush accentBrush,
        NativeSolidColorBrush selectionBrush)
    {
        var (red, green, blue) = (accent.R / 255f, accent.G / 255f, accent.B / 255f);

        var resources = new NativeResourceDictionary();
        resources.ThemeDictionaries[LightTheme] = CreateTheme(ThemeColorCalculator.CalculateDarkShade(red, green, blue, 1));
        resources.ThemeDictionaries[DarkTheme] = CreateTheme(ThemeColorCalculator.CalculateLightShade(red, green, blue, 2));

        // Without an entry of its own, high contrast would fall back to the "Default" dictionary.
        resources.ThemeDictionaries[HighContrastTheme] = new NativeResourceDictionary();

        return resources;

        NativeResourceDictionary CreateTheme((float Red, float Green, float Blue) fill)
        {
            var theme = new NativeResourceDictionary { ["SystemAccentColor"] = accent };

            for (var step = 1; step <= 3; step++)
            {
                theme[$"SystemAccentColorDark{step}"] = ToNative(ThemeColorCalculator.CalculateDarkShade(red, green, blue, step));
                theme[$"SystemAccentColorLight{step}"] = ToNative(ThemeColorCalculator.CalculateLightShade(red, green, blue, step));
            }

            foreach (var key in s_accentKeys)
                theme[key] = accentBrush;

            theme["TextControlSelectionHighlightColor"] = selectionBrush;

            var onAccentColor = ToNative(ThemeColorCalculator.CalculateOnColor(fill.Red, fill.Green, fill.Blue));
            var onAccentBrush = new NativeSolidColorBrush(onAccentColor);

            foreach (var key in s_onAccentKeys)
                theme[key] = onAccentBrush;

            foreach (var key in s_onAccentColorKeys)
                theme[key] = onAccentColor;

            return theme;
        }
    }

    /// <summary>
    /// Makes the controls in the open windows read their theme resources again. WinUI only does that when
    /// the theme changes, so the theme is switched and put back before the next frame is drawn.
    /// </summary>
    private static void RefreshWindows()
    {
        if (Microsoft.Maui.Controls.Application.Current is not { } application)
            return;

        foreach (var window in application.Windows)
        {
            if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window { Content: FrameworkElement root })
                RefreshThemeResources(root);
        }
    }

    internal static void RefreshThemeResources(FrameworkElement root)
    {
        var requestedTheme = root.RequestedTheme;

        root.RequestedTheme = root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        root.RequestedTheme = requestedTheme;
    }

    /// <summary>
    /// Calculates the background of selected text. WinUI always draws that text in white, so an accent on which
    /// white is not readable is darkened until it is.
    /// </summary>
    private static NativeColor CalculateSelectionColor(NativeColor accent)
    {
        const int steps = 20;
        var (red, green, blue) = (accent.R / 255f, accent.G / 255f, accent.B / 255f);
        var color = (Red: red, Green: green, Blue: blue);

        for (var step = 1; step <= steps && ThemeColorCalculator.CalculateOnColor(color.Red, color.Green, color.Blue).Red < 1f; step++)
            color = ThemeColorCalculator.BlackBlend(red, green, blue, step / (float)steps);

        return ToNative(color);
    }

    private static NativeColor ToNative((float Red, float Green, float Blue) color) =>
        ToNative(color.Red, color.Green, color.Blue);

    private static NativeColor ToNative(float red, float green, float blue) =>
        NativeColor.FromArgb(
            255,
            (byte)MathF.Round(red * 255f),
            (byte)MathF.Round(green * 255f),
            (byte)MathF.Round(blue * 255f));
}
