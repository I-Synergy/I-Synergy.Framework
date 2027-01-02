using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.UI.Maui.Platforms.Windows.Extensions;
using ISynergy.Framework.UI.Options;
using ISynergy.Framework.UI.Services;
using ISynergy.Framework.UI.Utilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Handlers;
using Moq;
using NativeApplication = Microsoft.UI.Xaml.Application;
using NativeColor = Windows.UI.Color;
using NativeControls = Microsoft.UI.Xaml.Controls;
using NativeResourceDictionary = Microsoft.UI.Xaml.ResourceDictionary;
using NativeSolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;

namespace ISynergy.Framework.UI.Maui;

/// <summary>
/// Changes the accent colour of a running application and checks the MAUI palette, the native WinUI
/// resources and native controls that existed before the change.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
[DoNotParallelize]
public class ThemeServiceAccentTests
{
    private const string Blue = "#2563EB";
    private const string Green = "#009726";
    private const string Yellow = "#FDE047";

    private static readonly string[] s_themes = ["Light", "Default"];

    private static void RunWithTheme(Action<Microsoft.Maui.Controls.Application, ThemeService> test) =>
        WinUiTestHost.Run(() =>
        {
            var previousAccent = Microsoft.Maui.Controls.Application.AccentColor;

            // The service only themes the framework's own application class.
            using var fixture = new FrameworkApplicationFixture();

            try
            {
                var localSettings = new Mock<ILocalSettings>();
                localSettings.SetupProperty(x => x.Color, Blue);
                localSettings.SetupProperty(x => x.Theme, Themes.Light);
                var settings = new Mock<ISettingsService>();
                settings.SetupGet(x => x.LocalSettings).Returns(localSettings.Object);

                using var service = new ThemeService(
                    settings.Object,
                    Microsoft.Extensions.Options.Options.Create(new ThemeColorOptions()),
                    NullLogger<ThemeService>.Instance);

                service.ApplyTheme();
                test(fixture.Application, service);
            }
            finally
            {
                Microsoft.Maui.Controls.Application.AccentColor = previousAccent;
            }
        });

    [TestMethod]
    public void SetAccentColor_PublishesTheWholePaletteWithoutApplyTheme() => RunWithTheme((application, service) =>
    {
        string[] keys =
        [
            "Primary", "Secondary", "Tertiary", "PrimaryForeground", "SecondaryForeground", "TertiaryForeground", "TintedGray500"
        ];

        service.SetAccentColor(Green);
        var afterChange = keys.Select(key => Find(application, key).ToArgbHex()).ToArray();

        service.ApplyTheme();
        var afterApply = keys.Select(key => Find(application, key).ToArgbHex()).ToArray();

        Assert.AreSequenceEqual(afterApply, afterChange);
        Assert.AreEqual(Green, afterChange[0]);
        Assert.AreNotEqual(afterChange[0], afterChange[1], "Secondary is a shade of the accent");
        Assert.AreNotEqual(afterChange[0], afterChange[2], "Tertiary is a shade of the accent");
        Assert.AreEqual("#FFFFFF", afterChange[3]);
        Assert.AreEqual(Green, Find(application, "AccentColor").ToArgbHex());
    });

    [TestMethod]
    public void SetAccentColor_PublishesDifferentShades() => RunWithTheme((application, service) =>
    {
        service.SetAccentColor(Green);

        string[] keys =
        [
            "SystemAccentColorDark3", "SystemAccentColorDark2", "SystemAccentColorDark1", "SystemAccentColor",
            "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3"
        ];

        var luminosities = keys.Select(key => Find(application, key).GetLuminosity()).ToArray();

        for (var i = 1; i < luminosities.Length; i++)
            Assert.IsGreaterThan(luminosities[i - 1], luminosities[i], $"{keys[i]} should be lighter than {keys[i - 1]}");

        foreach (var theme in s_themes)
        {
            var native = NativeTheme(theme);

            foreach (var key in keys)
                Assert.AreEqual(ToNative(Find(application, key)), (NativeColor)native[key], $"{theme}: {key}");
        }
    });

    [TestMethod]
    public void SetAccentColor_LeavesHighContrastAlone() => RunWithTheme((_, service) =>
    {
        service.SetAccentColor(Green);

        Assert.IsEmpty(NativeTheme("HighContrast"));
    });

    [TestMethod]
    [DataRow(Green, 255, 0, DisplayName = "Dark accent: white on the darker light-theme fill, black on the lighter dark-theme fill")]
    [DataRow(Yellow, 0, 0, DisplayName = "Light accent: black in both themes")]
    public void SetAccentColor_ChoosesTheNativeGlyphColorPerTheme(string accent, int light, int dark) => RunWithTheme((_, service) =>
    {
        service.SetAccentColor(accent);

        Assert.AreEqual((byte)light, Glyph("Light"));
        Assert.AreEqual((byte)dark, Glyph("Default"));
        Assert.AreEqual((byte)light, FlyoutRow("Light"));
        Assert.AreEqual((byte)dark, FlyoutRow("Default"));

        static byte Glyph(string theme) => ((NativeSolidColorBrush)NativeTheme(theme)["CheckBoxCheckGlyphForegroundChecked"]).Color.R;
        static byte FlyoutRow(string theme) => ((NativeColor)NativeTheme(theme)["TimePickerFlyoutPresenterHighlightForegroundColor"]).R;
    });

    [TestMethod]
    public void SetAccentColor_RepeatedChanges_KeepOneNativeDictionary() => RunWithTheme((_, service) =>
    {
        service.SetAccentColor(Green);
        var count = NativeApplication.Current.Resources.MergedDictionaries.Count;

        service.SetAccentColor(Yellow);
        service.SetAccentColor(Blue);
        service.ApplyTheme();

        Assert.HasCount(count, NativeApplication.Current.Resources.MergedDictionaries);
    });

    [TestMethod]
    public void SetAccentColor_RecolorsExistingFields() => RunWithTheme((_, service) =>
    {
        var entry = new NativeControls.TextBox();
        var editor = new NativeControls.TextBox();
        var searchBox = new NativeControls.AutoSuggestBox();
        var comboBox = new NativeControls.ComboBox();
        var datePicker = new NativeControls.CalendarDatePicker();
        var timePicker = new NativeControls.TimePicker();
        var button = new NativeControls.Button();
        var template = new NativeControls.StackPanel { Children = { new NativeControls.StackPanel { Children = { button } } } };

        // Runs the registered mappings, as MAUI does when it creates a field.
        Map<IEntry>(EntryHandler.Mapper, Mock.Of<IEntryHandler>(x => x.PlatformView == entry));
        Map<IEditor>(EditorHandler.Mapper, Mock.Of<IEditorHandler>(x => x.PlatformView == editor));
        Map<ISearchBar>(SearchBarHandler.Mapper, Mock.Of<ISearchBarHandler>(x => x.PlatformView == searchBox));
        Map<IDatePicker>(DatePickerHandler.Mapper, Mock.Of<IDatePickerHandler>(x => x.PlatformView == datePicker));
        Map<ITimePicker>(TimePickerHandler.Mapper, Mock.Of<ITimePickerHandler>(x => x.PlatformView == timePicker));

        // The picker mapper only accepts MAUI's own handler, and a time picker has no template outside a window.
        ControlAccentStyler.ApplyComboBoxAccent(comboBox);
        ControlAccentStyler.ApplyInnerButtonAccent(template);

        service.SetAccentColor(Green);

        var expected = ToNative(Color.FromArgb(Green));
        Assert.AreEqual(expected, BrushColor(entry.Resources["TextControlBorderBrushFocused"]));
        Assert.AreEqual(expected, BrushColor(entry.SelectionHighlightColor));
        Assert.AreEqual(expected, BrushColor(editor.Resources["TextControlBorderBrushFocused"]));
        Assert.AreEqual(expected, BrushColor(searchBox.Resources["TextControlBorderBrushFocused"]));
        Assert.AreEqual(expected, BrushColor(comboBox.Resources["ComboBoxBackgroundBorderBrushFocused"]));
        Assert.AreEqual(expected, BrushColor(comboBox.Resources["ComboBoxItemPillFillBrush"]));
        Assert.AreEqual(expected, BrushColor(datePicker.FocusVisualPrimaryBrush));
        Assert.AreEqual(expected, BrushColor(button.FocusVisualPrimaryBrush));
    });

    [TestMethod]
    public void SetAccentColor_KeepsSelectedTextReadable() => RunWithTheme((_, service) =>
    {
        var textBox = new NativeControls.TextBox();
        ControlAccentStyler.ApplyTextControlAccent(textBox);

        service.SetAccentColor(Yellow);

        // WinUI draws selected text in white.
        var selection = BrushColor(textBox.SelectionHighlightColor);
        Assert.AreEqual((1f, 1f, 1f), ThemeColorCalculator.CalculateOnColor(selection.R / 255f, selection.G / 255f, selection.B / 255f));
        Assert.AreEqual(selection, BrushColor(NativeTheme("Light")["TextControlSelectionHighlightColor"]));
        Assert.AreEqual(selection, BrushColor(NativeTheme("Default")["TextControlSelectionHighlightColor"]));
    });

    [TestMethod]
    public void RefreshThemeResources_PutsTheRequestedThemeBack() => WinUiTestHost.Run(() =>
    {
        foreach (var theme in Enum.GetValues<Microsoft.UI.Xaml.ElementTheme>())
        {
            var root = new NativeControls.StackPanel { RequestedTheme = theme };

            ControlAccentStyler.RefreshThemeResources(root);

            Assert.AreEqual(theme, root.RequestedTheme);
        }
    });

    private static void Map<TView>(IPropertyMapper mapper, IElementHandler handler)
        where TView : class, IElement
    {
        var mapping = mapper.GetProperty("AccentStyler");
        Assert.IsNotNull(mapping, $"{typeof(TView).Name} has no accent mapping.");
        mapping(handler, Mock.Of<TView>());
    }

    private static Color Find(Microsoft.Maui.Controls.Application application, string key) =>
        application.Resources.TryGetValue(key, out var value) && value is Color color
            ? color
            : throw new AssertFailedException($"The colour {key} is missing.");

    private static NativeResourceDictionary NativeTheme(string theme) =>
        NativeApplication.Current.Resources.MergedDictionaries
            .Last(x => x.ThemeDictionaries.ContainsKey(theme))
            .ThemeDictionaries[theme] as NativeResourceDictionary
        ?? throw new AssertFailedException($"The theme {theme} is missing.");

    private static NativeColor BrushColor(object brush) => ((NativeSolidColorBrush)brush).Color;

    private static NativeColor ToNative(Color color) =>
        NativeColor.FromArgb(
            255,
            (byte)MathF.Round(color.Red * 255f),
            (byte)MathF.Round(color.Green * 255f),
            (byte)MathF.Round(color.Blue * 255f));
}
