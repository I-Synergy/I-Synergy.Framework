using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.UI.Utilities;

namespace ISynergy.Framework.UI.Utilities;

[TestClass]
public class ThemeColorCalculatorTests
{
    private const float Tolerance = 0.001f;

    // Windows blue #0078D7
    private const float WindowsBlueRed = 0f;
    private const float WindowsBlueGreen = 120f / 255f;
    private const float WindowsBlueBlue = 215f / 255f;

    private static float Luminosity(float red, float green, float blue) =>
        (MathF.Max(red, MathF.Max(green, blue)) + MathF.Min(red, MathF.Min(green, blue))) / 2f;

    // ── WCAG 2.1 contrast helpers (used by the HTML preview generator) ───────

    private static float RelativeLuminance(float red, float green, float blue)
    {
        static float Channel(float value) =>
            value <= 0.03928f ? value / 12.92f : MathF.Pow((value + 0.055f) / 1.055f, 2.4f);

        return 0.2126f * Channel(red) + 0.7152f * Channel(green) + 0.0722f * Channel(blue);
    }

    private static float ContrastRatio(float red, float green, float blue, float otherRed, float otherGreen, float otherBlue)
    {
        float first = RelativeLuminance(red, green, blue);
        float second = RelativeLuminance(otherRed, otherGreen, otherBlue);

        return first > second
            ? (first + 0.05f) / (second + 0.05f)
            : (second + 0.05f) / (first + 0.05f);
    }

    /// <summary>
    /// Picks black or white — whichever yields the higher WCAG 2.1 contrast ratio against the
    /// supplied background. One of the two always reaches at least 4.5:1.
    /// </summary>
    private static string ContrastingTextColor(float red, float green, float blue) =>
        ContrastRatio(red, green, blue, 0f, 0f, 0f) >= ContrastRatio(red, green, blue, 1f, 1f, 1f)
            ? "#000"
            : "#fff";

    /// <summary>
    /// Lightens a palette heading until it reaches WCAG 2.1 AA (4.5:1) against the
    /// dark palette card (#1a1a1a). The swatches still show the unmodified colour.
    /// </summary>
    private static string ContrastingHeadingColor(float red, float green, float blue)
    {
        const float card = 26f / 255f;
        const float minimum = 4.5f;

        if (ContrastRatio(red, green, blue, card, card, card) >= minimum)
            return RgbToHex(red, green, blue);

        for (var step = 1; step <= 100; step++)
        {
            var factor = step / 100f;
            var r = red + (1f - red) * factor;
            var g = green + (1f - green) * factor;
            var b = blue + (1f - blue) * factor;

            if (ContrastRatio(r, g, b, card, card, card) >= minimum)
                return RgbToHex(r, g, b);
        }

        return "#FFFFFF";
    }

    // ── WhiteBlend ───────────────────────────────────────────────────────────

    [TestMethod]
    public void WhiteBlend_WithFactorZero_ReturnsOriginalColor()
    {
        var (red, green, blue) = ThemeColorCalculator.WhiteBlend(0.2f, 0.4f, 0.6f, 0f);

        Assert.AreEqual(0.2f, red, Tolerance);
        Assert.AreEqual(0.4f, green, Tolerance);
        Assert.AreEqual(0.6f, blue, Tolerance);
    }

    [TestMethod]
    public void WhiteBlend_WithFactorOne_ReturnsWhite()
    {
        var (red, green, blue) = ThemeColorCalculator.WhiteBlend(0.2f, 0.4f, 0.6f, 1f);

        Assert.AreEqual(1.0f, red, Tolerance);
        Assert.AreEqual(1.0f, green, Tolerance);
        Assert.AreEqual(1.0f, blue, Tolerance);
    }

    [TestMethod]
    public void WhiteBlend_BlackWithFactor025_ReturnsGray025()
    {
        var (red, green, blue) = ThemeColorCalculator.WhiteBlend(0f, 0f, 0f, 0.25f);

        Assert.AreEqual(0.25f, red, Tolerance);
        Assert.AreEqual(0.25f, green, Tolerance);
        Assert.AreEqual(0.25f, blue, Tolerance);
    }

    [TestMethod]
    public void WhiteBlend_WhiteWithAnyFactor_RemainsWhite()
    {
        var (red, green, blue) = ThemeColorCalculator.WhiteBlend(1f, 1f, 1f, 0.5f);

        Assert.AreEqual(1.0f, red, Tolerance);
        Assert.AreEqual(1.0f, green, Tolerance);
        Assert.AreEqual(1.0f, blue, Tolerance);
    }

    [TestMethod]
    public void WhiteBlend_ChannelsBlendIndependently()
    {
        // R=0, G=0.5, B=1 with factor=0.5 =>
        // R = 0 + (1-0)*0.5 = 0.5, G = 0.5 + (1-0.5)*0.5 = 0.75, B = 1 + (1-1)*0.5 = 1.0
        var (red, green, blue) = ThemeColorCalculator.WhiteBlend(0f, 0.5f, 1f, 0.5f);

        Assert.AreEqual(0.5f, red, Tolerance);
        Assert.AreEqual(0.75f, green, Tolerance);
        Assert.AreEqual(1.0f, blue, Tolerance);
    }

    [TestMethod]
    public void WhiteBlend_ProducesLighterColor()
    {
        var originalLum = Luminosity(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var (red, green, blue) = ThemeColorCalculator.WhiteBlend(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue, 0.25f);

        Assert.IsGreaterThan(originalLum, Luminosity(red, green, blue));
    }

    // ── BlackBlend ───────────────────────────────────────────────────────────

    [TestMethod]
    public void BlackBlend_WithFactorZero_ReturnsOriginalColor()
    {
        var (red, green, blue) = ThemeColorCalculator.BlackBlend(0.2f, 0.4f, 0.6f, 0f);

        Assert.AreEqual(0.2f, red, Tolerance);
        Assert.AreEqual(0.4f, green, Tolerance);
        Assert.AreEqual(0.6f, blue, Tolerance);
    }

    [TestMethod]
    public void BlackBlend_WithFactorOne_ReturnsBlack()
    {
        var (red, green, blue) = ThemeColorCalculator.BlackBlend(0.2f, 0.4f, 0.6f, 1f);

        Assert.AreEqual(0.0f, red, Tolerance);
        Assert.AreEqual(0.0f, green, Tolerance);
        Assert.AreEqual(0.0f, blue, Tolerance);
    }

    [TestMethod]
    public void BlackBlend_WhiteWithFactor025_ReturnsGray075()
    {
        var (red, green, blue) = ThemeColorCalculator.BlackBlend(1f, 1f, 1f, 0.25f);

        Assert.AreEqual(0.75f, red, Tolerance);
        Assert.AreEqual(0.75f, green, Tolerance);
        Assert.AreEqual(0.75f, blue, Tolerance);
    }

    [TestMethod]
    public void BlackBlend_BlackWithAnyFactor_RemainsBlack()
    {
        var (red, green, blue) = ThemeColorCalculator.BlackBlend(0f, 0f, 0f, 0.5f);

        Assert.AreEqual(0.0f, red, Tolerance);
        Assert.AreEqual(0.0f, green, Tolerance);
        Assert.AreEqual(0.0f, blue, Tolerance);
    }

    [TestMethod]
    public void BlackBlend_ChannelsScaleIndependently()
    {
        // R=0.8, G=0.4, B=0.2 with factor=0.5 => R=0.4, G=0.2, B=0.1
        var (red, green, blue) = ThemeColorCalculator.BlackBlend(0.8f, 0.4f, 0.2f, 0.5f);

        Assert.AreEqual(0.4f, red, Tolerance);
        Assert.AreEqual(0.2f, green, Tolerance);
        Assert.AreEqual(0.1f, blue, Tolerance);
    }

    [TestMethod]
    public void BlackBlend_ProducesDarkerColor()
    {
        var originalLum = Luminosity(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var (red, green, blue) = ThemeColorCalculator.BlackBlend(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue, 0.25f);

        Assert.IsLessThan(originalLum, Luminosity(red, green, blue));
    }

    // ── CalculateSecondary ───────────────────────────────────────────────────

    [TestMethod]
    public void CalculateSecondary_IsEquivalentToWhiteBlend010()
    {
        var secondary = ThemeColorCalculator.CalculateSecondary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var whiteBlend = ThemeColorCalculator.WhiteBlend(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue, 0.10f);

        Assert.AreEqual(whiteBlend.Red, secondary.Red, Tolerance);
        Assert.AreEqual(whiteBlend.Green, secondary.Green, Tolerance);
        Assert.AreEqual(whiteBlend.Blue, secondary.Blue, Tolerance);
    }

    [TestMethod]
    public void CalculateSecondary_IsLighterThanPrimary()
    {
        var (secondaryRed, secondaryGreen, secondaryBlue) = ThemeColorCalculator.CalculateSecondary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);

        Assert.IsGreaterThan(Luminosity(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue), Luminosity(secondaryRed, secondaryGreen, secondaryBlue));
    }

    [TestMethod]
    public void CalculateSecondary_Black_ReturnsGray010()
    {
        var (red, green, blue) = ThemeColorCalculator.CalculateSecondary(0f, 0f, 0f);

        Assert.AreEqual(0.10f, red, Tolerance);
        Assert.AreEqual(0.10f, green, Tolerance);
        Assert.AreEqual(0.10f, blue, Tolerance);
    }

    [TestMethod]
    public void CalculateSecondary_White_RemainsWhite()
    {
        var (red, green, blue) = ThemeColorCalculator.CalculateSecondary(1f, 1f, 1f);

        Assert.AreEqual(1.0f, red, Tolerance);
        Assert.AreEqual(1.0f, green, Tolerance);
        Assert.AreEqual(1.0f, blue, Tolerance);
    }

    [TestMethod]
    public void CalculateSecondary_IsDeterministic()
    {
        var first = ThemeColorCalculator.CalculateSecondary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var second = ThemeColorCalculator.CalculateSecondary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);

        Assert.AreEqual(first.Red, second.Red, Tolerance);
        Assert.AreEqual(first.Green, second.Green, Tolerance);
        Assert.AreEqual(first.Blue, second.Blue, Tolerance);
    }

    // ── CalculateTertiary ────────────────────────────────────────────────────

    [TestMethod]
    public void CalculateTertiary_IsEquivalentToBlackBlend025()
    {
        var tertiary = ThemeColorCalculator.CalculateTertiary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var blackBlend = ThemeColorCalculator.BlackBlend(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue, 0.25f);

        Assert.AreEqual(blackBlend.Red, tertiary.Red, Tolerance);
        Assert.AreEqual(blackBlend.Green, tertiary.Green, Tolerance);
        Assert.AreEqual(blackBlend.Blue, tertiary.Blue, Tolerance);
    }

    [TestMethod]
    public void CalculateTertiary_IsDarkerThanPrimary()
    {
        var (tertiaryRed, tertiaryGreen, tertiaryBlue) = ThemeColorCalculator.CalculateTertiary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);

        Assert.IsLessThan(Luminosity(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue), Luminosity(tertiaryRed, tertiaryGreen, tertiaryBlue));
    }

    [TestMethod]
    public void CalculateTertiary_White_ReturnsGray075()
    {
        var (red, green, blue) = ThemeColorCalculator.CalculateTertiary(1f, 1f, 1f);

        Assert.AreEqual(0.75f, red, Tolerance);
        Assert.AreEqual(0.75f, green, Tolerance);
        Assert.AreEqual(0.75f, blue, Tolerance);
    }

    [TestMethod]
    public void CalculateTertiary_Black_RemainsBlack()
    {
        var (red, green, blue) = ThemeColorCalculator.CalculateTertiary(0f, 0f, 0f);

        Assert.AreEqual(0.0f, red, Tolerance);
        Assert.AreEqual(0.0f, green, Tolerance);
        Assert.AreEqual(0.0f, blue, Tolerance);
    }

    [TestMethod]
    public void CalculateTertiary_IsDeterministic()
    {
        var first = ThemeColorCalculator.CalculateTertiary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var second = ThemeColorCalculator.CalculateTertiary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);

        Assert.AreEqual(first.Red, second.Red, Tolerance);
        Assert.AreEqual(first.Green, second.Green, Tolerance);
        Assert.AreEqual(first.Blue, second.Blue, Tolerance);
    }

    [TestMethod]
    public void Secondary_IsAlwaysLighterThanTertiary()
    {
        var (secondaryRed, secondaryGreen, secondaryBlue) = ThemeColorCalculator.CalculateSecondary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var (tertiaryRed, tertiaryGreen, tertiaryBlue) = ThemeColorCalculator.CalculateTertiary(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);

        Assert.IsGreaterThan(Luminosity(tertiaryRed, tertiaryGreen, tertiaryBlue), Luminosity(secondaryRed, secondaryGreen, secondaryBlue));
    }

    // ── CalculateOnColor ─────────────────────────────────────────────────────

    /// <summary>
    /// The number of leading (light) colours with black text per row of seven in <see cref="ThemeColors.Colors"/>.
    /// </summary>
    [TestMethod]
    [DataRow(0, 2, DisplayName = "Red")]
    [DataRow(1, 3, DisplayName = "Orange")]
    [DataRow(2, 4, DisplayName = "Yellow")]
    [DataRow(3, 3, DisplayName = "Green")]
    [DataRow(4, 2, DisplayName = "Blue")]
    [DataRow(5, 2, DisplayName = "Violet")]
    public void CalculateOnColor_ThemeColors_BlackOnLightAndWhiteOnDark(int row, int blackCount)
    {
        const int rowSize = 7;

        for (var i = 0; i < rowSize; i++)
        {
            var hex = ThemeColors.Colors[(row * rowSize) + i];

            Assert.AreEqual(i < blackCount ? "#000000" : "#FFFFFF", OnColor(hex), hex);
        }
    }

    [TestMethod]
    [DataRow("#009726", "#FFFFFF", DisplayName = "Dark green on which black has the higher contrast")]
    [DataRow("#0078D7", "#FFFFFF", DisplayName = "Windows blue")]
    [DataRow("#FFB900", "#000000", DisplayName = "Light yellow")]
    [DataRow("#000000", "#FFFFFF", DisplayName = "Black")]
    [DataRow("#FFFFFF", "#000000", DisplayName = "White")]
    public void CalculateOnColor_ReturnsReadableForeground(string background, string expected) =>
        Assert.AreEqual(expected, OnColor(background));

    [TestMethod]
    public void CalculateOnColor_DefaultThemeColor_SameOnPrimaryAndSecondary()
    {
        var (red, green, blue) = ParseHex(ThemeColors.Default);
        var secondary = ThemeColorCalculator.CalculateSecondary(red, green, blue);

        Assert.AreEqual(
            ThemeColorCalculator.CalculateOnColor(red, green, blue),
            ThemeColorCalculator.CalculateOnColor(secondary.Red, secondary.Green, secondary.Blue));
    }

    [TestMethod]
    public void CalculateSelectionBackground_WhiteIsReadableOnEveryThemeColor()
    {
        foreach (var hex in ThemeColors.Colors)
        {
            var accent = ParseHex(hex);
            var background = ThemeColorCalculator.CalculateSelectionBackground(accent.Red, accent.Green, accent.Blue);

            Assert.AreEqual((1f, 1f, 1f), ThemeColorCalculator.CalculateOnColor(background.Red, background.Green, background.Blue), hex);

            if (OnColor(hex) == "#FFFFFF")
                Assert.AreEqual(accent, background, $"{hex} is dark enough to stay unchanged");
        }
    }

    private static string OnColor(string background)
    {
        var (red, green, blue) = ParseHex(background);
        var foreground = ThemeColorCalculator.CalculateOnColor(red, green, blue);

        return RgbToHex(foreground.Red, foreground.Green, foreground.Blue).ToUpperInvariant();
    }

    // ── CalculateLightShade / CalculateDarkShade ─────────────────────────────

    [TestMethod]
    public void Shades_RunFromDarkestToLightest()
    {
        float[] luminosities =
        [
            Shade(ThemeColorCalculator.CalculateDarkShade, 3),
            Shade(ThemeColorCalculator.CalculateDarkShade, 2),
            Shade(ThemeColorCalculator.CalculateDarkShade, 1),
            Luminosity(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue),
            Shade(ThemeColorCalculator.CalculateLightShade, 1),
            Shade(ThemeColorCalculator.CalculateLightShade, 2),
            Shade(ThemeColorCalculator.CalculateLightShade, 3)
        ];

        for (var i = 1; i < luminosities.Length; i++)
            Assert.IsGreaterThan(luminosities[i - 1], luminosities[i], $"Shade {i} should be lighter than the one before");

        static float Shade(Func<float, float, float, int, (float Red, float Green, float Blue)> calculate, int step)
        {
            var (red, green, blue) = calculate(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue, step);
            return Luminosity(red, green, blue);
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(4)]
    public void Shades_UnknownStep_Throws(int step)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ThemeColorCalculator.CalculateLightShade(0f, 0f, 0f, step));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ThemeColorCalculator.CalculateDarkShade(0f, 0f, 0f, step));
    }

    // ── CalculateTintedGrays ─────────────────────────────────────────────────

    [TestMethod]
    public void CalculateTintedGrays_Returns11Entries()
    {
        var grays = ThemeColorCalculator.CalculateTintedGrays(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);

        Assert.HasCount(20, grays);
    }

    [TestMethod]
    public void CalculateTintedGrays_ContainsAllExpectedKeys()
    {
        var grays = ThemeColorCalculator.CalculateTintedGrays(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var expectedKeys = new[] { "000", "050", "100", "150", "200", "250", "300", "350", "400", "450", "500", "550", "600", "650", "700", "750", "800", "850", "900", "950" };

        foreach (var key in expectedKeys)
            Assert.IsTrue(grays.ContainsKey(key), $"Missing key: {key}");
    }

    [TestMethod]
    public void CalculateTintedGrays_Gray000IsLighterThanGray950()
    {
        var grays = ThemeColorCalculator.CalculateTintedGrays(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var (r000, g000, b000) = grays["000"];
        var (r950, g950, b950) = grays["950"];

        Assert.IsGreaterThan(Luminosity(r950, g950, b950), Luminosity(r000, g000, b000));
    }

    [TestMethod]
    public void CalculateTintedGrays_ShadesAreMonotonicallyDarkening()
    {
        var grays = ThemeColorCalculator.CalculateTintedGrays(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var keys = new[] { "000", "050", "100", "150", "200", "250", "300", "350", "400", "450", "500", "550", "600", "650", "700", "750", "800", "850", "900", "950" };
        float previousLuminosity = float.MaxValue;

        foreach (var key in keys)
        {
            var (red, green, blue) = grays[key];
            float luminosity = Luminosity(red, green, blue);
            Assert.IsLessThanOrEqualTo(previousLuminosity + Tolerance, luminosity, $"Gray {key} ({luminosity:F4}) should not be lighter than previous ({previousLuminosity:F4})");
            previousLuminosity = luminosity;
        }
    }

    [TestMethod]
    public void CalculateTintedGrays_AllChannelsInValidRange()
    {
        var grays = ThemeColorCalculator.CalculateTintedGrays(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);

        foreach (var (key, (red, green, blue)) in grays)
        {
            Assert.IsTrue(red is >= 0f and <= 1f, $"Key {key}: Red {red:F4} out of [0,1]");
            Assert.IsTrue(green is >= 0f and <= 1f, $"Key {key}: Green {green:F4} out of [0,1]");
            Assert.IsTrue(blue is >= 0f and <= 1f, $"Key {key}: Blue {blue:F4} out of [0,1]");
        }
    }

    [TestMethod]
    public void CalculateTintedGrays_BlackPrimary_ProducesNeutralGrays()
    {
        var grays = ThemeColorCalculator.CalculateTintedGrays(0f, 0f, 0f);

        foreach (var (key, (red, green, blue)) in grays)
        {
            float chroma = MathF.Max(red, MathF.Max(green, blue)) - MathF.Min(red, MathF.Min(green, blue));
            Assert.IsLessThan(0.01f, chroma, $"Key {key}: chroma ({chroma:F4}) should be near zero for black primary");
        }
    }

    [TestMethod]
    public void CalculateTintedGrays_DifferentPrimaryHues_ProduceDifferentTints()
    {
        var blueGrays = ThemeColorCalculator.CalculateTintedGrays(0f, 0f, 1f);
        var redGrays = ThemeColorCalculator.CalculateTintedGrays(1f, 0f, 0f);
        var (blueR, _, _) = blueGrays["500"];
        var (redR, _, _) = redGrays["500"];

        Assert.AreNotEqual(blueR, redR, Tolerance, "Blue and red primaries should produce different gray tints");
    }

    [TestMethod]
    public void CalculateTintedGrays_IsDeterministic()
    {
        var first = ThemeColorCalculator.CalculateTintedGrays(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);
        var second = ThemeColorCalculator.CalculateTintedGrays(WindowsBlueRed, WindowsBlueGreen, WindowsBlueBlue);

        foreach (var key in first.Keys)
        {
            var (r1, g1, b1) = first[key];
            var (r2, g2, b2) = second[key];
            Assert.AreEqual(r1, r2, Tolerance, $"Key {key}: Red mismatch");
            Assert.AreEqual(g1, g2, Tolerance, $"Key {key}: Green mismatch");
            Assert.AreEqual(b1, b2, Tolerance, $"Key {key}: Blue mismatch");
        }
    }

    // ── HTML Color Preview ────────────────────────────────────────────────────

    [TestMethod]
    public void GenerateColorPreviewHtml()
    {
        var palettes = ThemeColors.Colors
            .Select(hex =>
            {
                var (red, green, blue) = ParseHex(hex);
                return (Name: hex.ToUpperInvariant(), Red: red, Green: green, Blue: blue);
            })
            .ToList();

        var html = BuildPreviewHtml(palettes, navGroupSize: 7);
        var outputPath = Path.Combine(FindSolutionRoot(), "theme-color-preview.html");
        File.WriteAllText(outputPath, html);
        Console.WriteLine($"[ThemeColorPreview] {outputPath}");
        Assert.IsTrue(File.Exists(outputPath));
    }

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               dir.GetFiles("*.sln").Length == 0 &&
               dir.GetFiles("*.slnx").Length == 0)
            dir = dir.Parent;
        return dir?.FullName ?? AppContext.BaseDirectory;
    }

    private static (float Red, float Green, float Blue) ParseHex(string hex)
    {
        var h = hex.TrimStart('#');
        return (
            Convert.ToByte(h[0..2], 16) / 255f,
            Convert.ToByte(h[2..4], 16) / 255f,
            Convert.ToByte(h[4..6], 16) / 255f
        );
    }

    private static string BuildPreviewHtml(
        IList<(string Name, float Red, float Green, float Blue)> palettes,
        int navGroupSize = 0)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(HtmlPageHeader());
        sb.Append(BuildNavBar(palettes, navGroupSize));
        foreach (var (name, red, green, blue) in palettes)
            sb.Append(BuildPaletteSection(name, red, green, blue));
        sb.Append("</main>\n</body>\n</html>");
        return sb.ToString();
    }

    private static string BuildNavBar(
        IList<(string Name, float Red, float Green, float Blue)> palettes,
        int groupSize)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("<nav id=\"color-nav\">\n<span class=\"nav-title\">Colors</span>\n");

        if (groupSize > 0)
        {
            for (int i = 0; i < palettes.Count; i += groupSize)
            {
                sb.Append("<div class=\"nav-group\">\n");
                int end = Math.Min(i + groupSize, palettes.Count);
                for (int j = i; j < end; j++)
                {
                    var (name, red, green, blue) = palettes[j];
                    var pid = name.TrimStart('#').ToLowerInvariant();
                    var hex = RgbToHex(red, green, blue);
                    sb.Append($"<button type=\"button\" class=\"nav-dot\" style=\"background:{hex}\" onclick=\"go('{pid}')\" aria-label=\"{name}\" title=\"{name}\"></button>\n");
                }
                sb.Append("</div>\n");
            }
        }
        else
        {
            foreach (var (name, red, green, blue) in palettes)
            {
                var pid = name.TrimStart('#').ToLowerInvariant();
                var hex = RgbToHex(red, green, blue);
                sb.Append($"<button type=\"button\" class=\"nav-dot\" style=\"background:{hex}\" onclick=\"go('{pid}')\" aria-label=\"{name}\" title=\"{name}\"></button>\n");
            }
        }

        sb.Append("</nav>\n");
        return sb.ToString();
    }

    private static string HtmlPageHeader() =>
        """
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <title>Theme Color Preview — I-Synergy Framework</title>
        <style>
          *{box-sizing:border-box;margin:0;padding:0;}
          body{font-family:-apple-system,BlinkMacSystemFont,"Segoe UI Variable","Segoe UI",sans-serif;background:#111;color:#fff;padding:32px;}
          h1{font-size:20px;font-weight:600;color:#e0e0e0;letter-spacing:-0.02em;margin:0;}
          h2{font-size:15px;font-weight:600;margin:0 0 18px;}
          h3{font-size:9px;font-weight:700;text-transform:uppercase;letter-spacing:.1em;color:#9a9a9a;margin:0 0 7px;}
          #color-nav{
            position:sticky;top:0;z-index:100;
            background:rgba(17,17,17,.97);backdrop-filter:blur(10px);
            padding:12px 32px;margin:-32px -32px 32px;
            border-bottom:1px solid #242424;
            display:flex;flex-wrap:wrap;gap:8px;align-items:center;
          }
          .nav-title{font-size:11px;font-weight:700;color:#9a9a9a;margin-right:4px;white-space:nowrap;}
          .nav-group{display:flex;gap:4px;}
          .nav-dot{
            width:22px;height:22px;border-radius:5px;cursor:pointer;padding:0;
            border:1px solid rgba(255,255,255,.07);appearance:none;
          }
          @media (prefers-reduced-motion: no-preference){
            .nav-dot:hover{transform:scale(1.35);box-shadow:0 3px 10px rgba(0,0,0,.5);}
            .nav-dot{transition:transform .12s,box-shadow .12s;}
          }
          .palette{background:#1a1a1a;border-radius:14px;padding:26px;margin-bottom:24px;border:1px solid #242424;scroll-margin-top:62px;}
          .row{display:flex;gap:5px;margin-bottom:18px;flex-wrap:wrap;}
          .swatch{min-width:52px;flex:1;height:64px;border-radius:8px;display:flex;flex-direction:column;
                  justify-content:flex-end;padding:5px 7px;font-size:9px;font-weight:600;cursor:default;}
          @media (prefers-reduced-motion: no-preference){
            .swatch:hover{transform:scale(1.06) translateY(-2px);}
            .swatch{transition:transform .1s;}
          }
          .swatch .name{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
          .swatch .hex{font-size:8px;margin-top:2px;font-family:monospace;}
          .themes{display:grid;grid-template-columns:1fr 1fr;gap:10px;}
          .theme-panel{border-radius:10px;padding:18px;}
          .theme-panel .row{margin-bottom:0;}
          .theme-panel[data-theme="light"] h3{color:#555;}
          .theme-panel .swatch{height:52px;min-width:40px;}
        </style>
        <script>function go(id){document.getElementById(id).scrollIntoView({behavior:'smooth',block:'start'});}</script>
        </head>
        <body>
        <main>
        """;

    private static string BuildPaletteSection(string name, float red, float green, float blue)
    {
        var grays = ThemeColorCalculator.CalculateTintedGrays(red, green, blue);
        var secondary = ThemeColorCalculator.CalculateSecondary(red, green, blue);
        var tertiary = ThemeColorCalculator.CalculateTertiary(red, green, blue);
        var pid = name.TrimStart('#').ToLowerInvariant();
        var hex = RgbToHex(red, green, blue);
        var heading = ContrastingHeadingColor(red, green, blue);

        var sb = new System.Text.StringBuilder();
        sb.Append($"<section class=\"palette\" id=\"{pid}\" data-palette=\"{pid}\">\n");
        sb.Append($"<h2 style=\"color:{heading}\">{name}</h2>\n");

        // Primary palette
        sb.Append("<h3>Primary Palette</h3>\n<div class=\"row\">\n");
        sb.Append(BuildSwatch(pid, "tertiary", "Tertiary", tertiary.Red, tertiary.Green, tertiary.Blue));
        sb.Append(BuildSwatch(pid, "primary", "Primary", red, green, blue));
        sb.Append(BuildSwatch(pid, "secondary", "Secondary", secondary.Red, secondary.Green, secondary.Blue));
        sb.Append("</div>\n");

        // White blend scale
        sb.Append("<h3>White Blend → +10% steps</h3>\n<div class=\"row\">\n");
        for (int i = 1; i <= 9; i++)
        {
            var (wr, wg, wb) = ThemeColorCalculator.WhiteBlend(red, green, blue, i / 10f);
            sb.Append(BuildSwatch(pid, $"white-blend-{i * 10}", $"+{i * 10}%", wr, wg, wb));
        }
        sb.Append("</div>\n");

        // Black blend scale
        sb.Append("<h3>Black Blend → -10% steps</h3>\n<div class=\"row\">\n");
        for (int i = 1; i <= 9; i++)
        {
            var (br, bg2, bb) = ThemeColorCalculator.BlackBlend(red, green, blue, i / 10f);
            sb.Append(BuildSwatch(pid, $"black-blend-{i * 10}", $"-{i * 10}%", br, bg2, bb));
        }
        sb.Append("</div>\n");

        // Tinted gray scale
        sb.Append("<h3>Tinted Gray Scale</h3>\n<div class=\"row\">\n");
        foreach (var (key, (gr, gg, gb)) in grays)
            sb.Append(BuildSwatch(pid, $"tinted-gray-{key}", key, gr, gg, gb));
        sb.Append("</div>\n");

        // Semantic swatches — light + dark side by side
        sb.Append("<h3>Semantic Brushes</h3>\n<div class=\"themes\">\n");
        sb.Append(BuildSemanticPanel(pid, "Light Theme", red, green, blue, grays, isDark: false));
        sb.Append(BuildSemanticPanel(pid, "Dark Theme", red, green, blue, grays, isDark: true));
        sb.Append("</div>\n");

        sb.Append("</section>\n");
        return sb.ToString();
    }

    private static string BuildSemanticPanel(
        string paletteId, string label,
        float primaryRed, float primaryGreen, float primaryBlue,
        IReadOnlyDictionary<string, (float Red, float Green, float Blue)> grays,
        bool isDark)
    {
        var (bgR, bgG, bgB) = grays[isDark ? "950" : "000"];
        var theme = isDark ? "dark" : "light";

        // Keys mirror DynamicThemeResourceDictionary semantics
        var semantics = new (string Key, string Label, (float Red, float Green, float Blue) Color)[]
        {
            ("tinted-background", "Background", grays[isDark ? "950" : "000"]),
            ("tinted-surface",    "Surface",    grays[isDark ? "900" : "100"]),
            ("tinted-control",    "Control",    grays[isDark ? "800" : "200"]),
            ("tinted-disabled",   "Disabled",   grays[isDark ? "600" : "400"]),
            ("tinted-border",     "Border",     grays[isDark ? "600" : "200"]),
            ("tinted-secondary",  "Secondary",  grays[isDark ? "500" : "300"]),
            ("primary-accent",    "Accent",     (primaryRed, primaryGreen, primaryBlue)),
        };

        var sb = new System.Text.StringBuilder();
        sb.Append($"<div class=\"theme-panel\" data-theme=\"{theme}\" style=\"background:{RgbToHex(bgR, bgG, bgB)}\">\n");
        sb.Append($"<h3>{label}</h3>\n<div class=\"row\">\n");
        foreach (var (key, lbl, (r, g, b)) in semantics)
            sb.Append(BuildSwatch(paletteId, key, lbl, r, g, b, theme));
        sb.Append("</div>\n</div>\n");
        return sb.ToString();
    }

    private static string BuildSwatch(
        string paletteId, string key, string label,
        float red, float green, float blue, string? theme = null)
    {
        var hex = RgbToHex(red, green, blue);
        var textColor = ContrastingTextColor(red, green, blue);
        var themeAttr = theme is null ? "" : $" data-theme=\"{theme}\"";
        return $"<div class=\"swatch\" data-palette=\"{paletteId}\" data-key=\"{key}\" data-hex=\"{hex}\"{themeAttr} style=\"background:{hex};color:{textColor}\" title=\"{key}\"><span class=\"name\">{label}</span><span class=\"hex\">{hex}</span></div>\n";
    }

    private static string RgbToHex(float red, float green, float blue)
    {
        var r = (byte)MathF.Round(Math.Clamp(red, 0f, 1f) * 255f);
        var g = (byte)MathF.Round(Math.Clamp(green, 0f, 1f) * 255f);
        var b = (byte)MathF.Round(Math.Clamp(blue, 0f, 1f) * 255f);
        return $"#{r:X2}{g:X2}{b:X2}";
    }
}
