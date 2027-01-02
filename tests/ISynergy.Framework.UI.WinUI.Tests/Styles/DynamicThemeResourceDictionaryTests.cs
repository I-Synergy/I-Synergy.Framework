using ISynergy.Framework.UI.Styles;
using System.Reflection;
using Windows.UI;

namespace ISynergy.Framework.UI.WinUI.Styles;

/// <summary>
/// Tests for the color-conversion helpers extracted from
/// <see cref="DynamicThemeResourceDictionary"/> while splitting the theme palette construction
/// into <c>BuildInnerThemeDictionary</c>, <c>AddTintedBrushes</c> and <c>AddAppDesignTokens</c>.
/// <para>
/// The dictionary itself derives from the COM-backed WinUI <c>ResourceDictionary</c> (and creates
/// <c>SolidColorBrush</c> instances), which cannot be activated in a plain unit-test host, so the
/// pure-color math (<c>FromFloats</c>/<c>ToFloats</c>) that every palette value flows through is
/// verified directly.
/// </para>
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class DynamicThemeResourceDictionaryTests
{
    private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    private const float Tolerance = 1f / 255f;

    [TestMethod]
    [DataRow(0f, 0f, 0f, 0, 0, 0)]
    [DataRow(1f, 1f, 1f, 255, 255, 255)]
    [DataRow(1f, 0f, 0f, 255, 0, 0)]
    [DataRow(0f, 1f, 0f, 0, 255, 0)]
    [DataRow(0f, 0f, 1f, 0, 0, 255)]
    [DataRow(0.2f, 0.4f, 0.6f, 51, 102, 153)]
    public void FromFloats_ScalesUnitRangeToBytes(float red, float green, float blue, int expectedRed, int expectedGreen, int expectedBlue)
    {
        var color = InvokeFromFloats(red, green, blue);

        Assert.AreEqual(255, color.A, "Theme colors are always fully opaque");
        Assert.AreEqual((byte)expectedRed, color.R);
        Assert.AreEqual((byte)expectedGreen, color.G);
        Assert.AreEqual((byte)expectedBlue, color.B);
    }

    [TestMethod]
    public void FromFloats_WithTuple_MatchesScalarOverload()
    {
        var fromTuple = InvokeFromFloats(new ValueTuple<float, float, float>(0.2f, 0.4f, 0.6f));
        var fromScalars = InvokeFromFloats(0.2f, 0.4f, 0.6f);

        Assert.AreEqual(fromScalars, fromTuple);
    }

    [TestMethod]
    public void ToFloats_ScalesBytesToUnitRange()
    {
        var color = Color.FromArgb(255, 255, 128, 0);

        var (red, green, blue) = InvokeToFloats(color);

        Assert.AreEqual(1f, red);
        Assert.AreEqual(128f / 255f, green);
        Assert.AreEqual(0f, blue);
    }

    [TestMethod]
    public void ToFloats_IgnoresAlphaChannel()
    {
        var transparent = Color.FromArgb(0, 255, 128, 0);
        var opaque = Color.FromArgb(255, 255, 128, 0);

        Assert.AreEqual(InvokeToFloats(opaque), InvokeToFloats(transparent));
    }

    [TestMethod]
    public void ToFloats_RoundTripsThroughFromFloats()
    {
        var (red, green, blue) = InvokeToFloats(InvokeFromFloats(0.1f, 0.5f, 0.9f));

        Assert.AreEqual(0.1f, red, Tolerance);
        Assert.AreEqual(0.5f, green, Tolerance);
        Assert.AreEqual(0.9f, blue, Tolerance);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CreateAccentColors_RunFromDarkestToLightestInBothThemes(bool isDark)
    {
        var colors = DynamicThemeResourceDictionary.CreateAccentColors(Color.FromArgb(255, 0x00, 0x97, 0x26), isDark);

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
    public void CreateAccentColors_TextOnTheFillIsReadable(int red, int green, int blue, bool isDark, int expected)
    {
        var accent = Color.FromArgb(255, (byte)red, (byte)green, (byte)blue);
        var text = Color.FromArgb(255, (byte)expected, (byte)expected, (byte)expected);

        Assert.AreEqual(text, DynamicThemeResourceDictionary.CalculateOnAccentFill(accent, isDark));
        Assert.AreEqual(text, DynamicThemeResourceDictionary.CreateAccentColors(accent, isDark)["TimePickerFlyoutPresenterHighlightForegroundColor"]);
    }

    private static Color InvokeFromFloats(float red, float green, float blue)
    {
        var method = typeof(DynamicThemeResourceDictionary).GetMethod(
            "FromFloats", PrivateStatic, null, [typeof(float), typeof(float), typeof(float)], null);

        Assert.IsNotNull(method, "FromFloats(float, float, float) must remain a private static helper");

        return (Color)method.Invoke(null, [red, green, blue])!;
    }

    private static Color InvokeFromFloats((float Red, float Green, float Blue) color)
    {
        var method = typeof(DynamicThemeResourceDictionary).GetMethod(
            "FromFloats", PrivateStatic, null, [typeof((float, float, float))], null);

        Assert.IsNotNull(method, "FromFloats((float, float, float)) must remain a private static helper");

        return (Color)method.Invoke(null, [color])!;
    }

    private static (float Red, float Green, float Blue) InvokeToFloats(Color color)
    {
        var method = typeof(DynamicThemeResourceDictionary).GetMethod(
            "ToFloats", PrivateStatic, null, [typeof(Color)], null);

        Assert.IsNotNull(method, "ToFloats(Color) must remain a private static helper");

        return ((float Red, float Green, float Blue))method.Invoke(null, [color])!;
    }
}
