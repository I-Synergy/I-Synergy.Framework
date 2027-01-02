using ISynergy.Framework.UI.Styles;
using Windows.UI;

namespace ISynergy.Framework.UI.WinUI.Styles;

/// <summary>
/// Tests for <see cref="AccentResources"/>.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class AccentResourcesTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CreateColors_RunFromDarkestToLightestInBothThemes(bool isDark)
    {
        var colors = AccentResources.CreateColors(Color.FromArgb(255, 0x00, 0x97, 0x26), isDark);

        string[] keys =
        [
            "SystemAccentColorDark3", "SystemAccentColorDark2", "SystemAccentColorDark1", "SystemAccentColor",
            "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3"
        ];

        for (var i = 1; i < keys.Length; i++)
            Assert.IsGreaterThan(Brightness(colors[keys[i - 1]]), Brightness(colors[keys[i]]), $"{keys[i]} should be lighter than {keys[i - 1]}");

        static int Brightness(Color color) => color.R + color.G + color.B;
    }

    [TestMethod]
    [DataRow(0x00, 0x97, 0x26, false, 255, DisplayName = "Dark green, light theme: white")]
    [DataRow(0x00, 0x97, 0x26, true, 0, DisplayName = "Dark green, dark theme: black on the lighter fill")]
    [DataRow(0xFD, 0xE0, 0x47, false, 0, DisplayName = "Yellow, light theme: black")]
    [DataRow(0xFD, 0xE0, 0x47, true, 0, DisplayName = "Yellow, dark theme: black")]
    public void CreateColors_TextOnTheFillIsReadable(int red, int green, int blue, bool isDark, int expected)
    {
        var accent = Color.FromArgb(255, (byte)red, (byte)green, (byte)blue);
        var text = Color.FromArgb(255, (byte)expected, (byte)expected, (byte)expected);

        Assert.AreEqual(text, AccentResources.CreateBrushColors(accent, isDark)["AccentButtonForeground"]);
        Assert.AreEqual(text, AccentResources.CreateColors(accent, isDark)["TimePickerFlyoutPresenterHighlightForegroundColor"]);
    }

    [TestMethod]
    [DataRow(0x00, 0x97, 0x26, 255, DisplayName = "Dark green: white")]
    [DataRow(0xFD, 0xE0, 0x47, 0, DisplayName = "Yellow: black")]
    public void CreateBrushColors_TextOnTheAccentItselfIsTheSameInBothThemes(int red, int green, int blue, int expected)
    {
        var accent = Color.FromArgb(255, (byte)red, (byte)green, (byte)blue);
        var text = Color.FromArgb(255, (byte)expected, (byte)expected, (byte)expected);

        Assert.AreEqual(text, AccentResources.CreateBrushColors(accent, isDark: false)["AppInkBrush"]);
        Assert.AreEqual(text, AccentResources.CreateBrushColors(accent, isDark: true)["AppInkBrush"]);
    }

    [TestMethod]
    public void CreateBrushColors_DarkensTheSelectionOnlyForALightAccent()
    {
        var green = Color.FromArgb(255, 0x00, 0x97, 0x26);
        var yellow = Color.FromArgb(255, 0xFD, 0xE0, 0x47);

        Assert.AreEqual(green, AccentResources.CreateBrushColors(green, isDark: false)["TextControlSelectionHighlightColor"]);
        Assert.IsLessThan(yellow.R, AccentResources.CreateBrushColors(yellow, isDark: false)["TextControlSelectionHighlightColor"].R);
    }
}
