namespace ISynergy.Framework.UI.Utilities;

public static class ThemeColorCalculator
{
    private static readonly string[] GrayKeys =
    [
        "000", "050", "100", "150", "200", "250", "300", "350",
        "400", "450", "500", "550", "600", "650", "700", "750",
        "800", "850", "900", "950"
    ];

    private const float TintedSaturationFactor = 0.10f;
    private const float LightestL = 245f / 255f; // "000"
    private const float DarkestL  =  10f / 255f; // "950"

    /// <summary>
    /// The lowest WCAG contrast at which white text is used on an accent surface. 3:1 is the WCAG AA
    /// minimum for large text and user interface components.
    /// </summary>
    private const float MinimumWhiteContrast = 3f;

    // Steps of the accent shades, equal to the ones the WinUI head blends with.
    private static readonly float[] LightShadeFactors = [0.12f, 0.24f, 0.36f];
    private static readonly float[] DarkShadeFactors = [0.08f, 0.16f, 0.25f];

    public static (float Red, float Green, float Blue) WhiteBlend(float red, float green, float blue, float factor) =>
        (red + (1f - red) * factor, green + (1f - green) * factor, blue + (1f - blue) * factor);

    public static (float Red, float Green, float Blue) BlackBlend(float red, float green, float blue, float factor) =>
        (red * (1f - factor), green * (1f - factor), blue * (1f - factor));

    /// <summary>
    /// Derives the secondary accent surface: the primary colour blended 10% towards white.
    /// </summary>
    /// <remarks>
    /// The step is deliberately small. Secondary is used as a default button background and is paired
    /// with the palette's <c>SecondaryForeground</c>; a larger step makes more accents switch to black text
    /// on Secondary while Primary keeps white, which reads as an inverted label next to the primary button.
    /// </remarks>
    public static (float Red, float Green, float Blue) CalculateSecondary(float red, float green, float blue) =>
        WhiteBlend(red, green, blue, 0.10f);

    public static (float Red, float Green, float Blue) CalculateTertiary(float red, float green, float blue) =>
        BlackBlend(red, green, blue, 0.25f);

    /// <summary>
    /// Calculates a lighter shade of the accent colour (<c>SystemAccentColorLight1</c> to <c>Light3</c>).
    /// </summary>
    /// <param name="red">Accent red channel, 0–1.</param>
    /// <param name="green">Accent green channel, 0–1.</param>
    /// <param name="blue">Accent blue channel, 0–1.</param>
    /// <param name="step">The step, 1 (closest to the accent) to 3 (lightest).</param>
    /// <returns>The lighter shade.</returns>
    public static (float Red, float Green, float Blue) CalculateLightShade(float red, float green, float blue, int step) =>
        WhiteBlend(red, green, blue, GetShadeFactor(LightShadeFactors, step));

    /// <summary>
    /// Calculates a darker shade of the accent colour (<c>SystemAccentColorDark1</c> to <c>Dark3</c>).
    /// </summary>
    /// <param name="red">Accent red channel, 0–1.</param>
    /// <param name="green">Accent green channel, 0–1.</param>
    /// <param name="blue">Accent blue channel, 0–1.</param>
    /// <param name="step">The step, 1 (closest to the accent) to 3 (darkest).</param>
    /// <returns>The darker shade.</returns>
    public static (float Red, float Green, float Blue) CalculateDarkShade(float red, float green, float blue, int step) =>
        BlackBlend(red, green, blue, GetShadeFactor(DarkShadeFactors, step));

    private static float GetShadeFactor(float[] factors, int step)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(step, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(step, factors.Length);

        return factors[step - 1];
    }

    /// <summary>
    /// Chooses the foreground (black or white) for an accent background: white on dark colours, black on light ones.
    /// </summary>
    /// <remarks>
    /// White is used as soon as it reaches 3:1, also when black would contrast more. Picking the highest contrast
    /// puts black text on colours that people see as dark, such as <c>#009726</c> (white 3.9:1, black 5.4:1).
    /// Between 3:1 and 4.5:1 white is below the WCAG AA minimum for small text; this is a deliberate choice.
    /// Pass the colour the text is really drawn on: where a theme uses another shade of the accent, the
    /// foreground can differ between light and dark.
    /// </remarks>
    /// <param name="red">Background red channel, 0–1.</param>
    /// <param name="green">Background green channel, 0–1.</param>
    /// <param name="blue">Background blue channel, 0–1.</param>
    /// <returns>White when it is readable on the background, otherwise black.</returns>
    public static (float Red, float Green, float Blue) CalculateOnColor(float red, float green, float blue)
    {
        var contrastWithWhite = 1.05f / (RelativeLuminance(red, green, blue) + 0.05f);

        return contrastWithWhite >= MinimumWhiteContrast
            ? (1f, 1f, 1f)
            : (0f, 0f, 0f);
    }

    /// <summary>
    /// Calculates the background of selected text. WinUI always draws that text in white, so an accent on which
    /// white is not readable is darkened until it is.
    /// </summary>
    /// <param name="red">Accent red channel, 0–1.</param>
    /// <param name="green">Accent green channel, 0–1.</param>
    /// <param name="blue">Accent blue channel, 0–1.</param>
    /// <returns>The accent, or the lightest darker step on which white is readable.</returns>
    public static (float Red, float Green, float Blue) CalculateSelectionBackground(float red, float green, float blue)
    {
        const int steps = 20;
        var color = (Red: red, Green: green, Blue: blue);

        for (var step = 1; step <= steps && CalculateOnColor(color.Red, color.Green, color.Blue).Red < 1f; step++)
            color = BlackBlend(red, green, blue, step / (float)steps);

        return color;
    }

    private static float RelativeLuminance(float red, float green, float blue) =>
        (0.2126f * Linearize(red)) + (0.7152f * Linearize(green)) + (0.0722f * Linearize(blue));

    private static float Linearize(float channel) =>
        channel <= 0.03928f
            ? channel / 12.92f
            : MathF.Pow((channel + 0.055f) / 1.055f, 2.4f);

    public static IReadOnlyDictionary<string, (float Red, float Green, float Blue)> CalculateTintedGrays(float red, float green, float blue)
    {
        var (hue, saturation, _) = RgbToHsl(red, green, blue);
        float tintedSaturation = saturation * TintedSaturationFactor;
        float stepL = (LightestL - DarkestL) / (GrayKeys.Length - 1);

        var result = new Dictionary<string, (float Red, float Green, float Blue)>(GrayKeys.Length);
        for (int i = 0; i < GrayKeys.Length; i++)
            result[GrayKeys[i]] = HslToRgb(hue, tintedSaturation, LightestL - i * stepL);
        return result;
    }

    private static (float Hue, float Saturation, float Lightness) RgbToHsl(float red, float green, float blue)
    {
        float max = MathF.Max(red, MathF.Max(green, blue));
        float min = MathF.Min(red, MathF.Min(green, blue));
        float delta = max - min;
        float lightness = (max + min) / 2f;
        float saturation = delta < 1e-6f ? 0f : delta / (1f - MathF.Abs(2f * lightness - 1f));
        float hue;
        if (delta < 1e-6f) hue = 0f;
        else if (red >= green && red >= blue) hue = 60f * (((green - blue) / delta) % 6f);
        else if (green >= blue) hue = 60f * ((blue - red) / delta + 2f);
        else hue = 60f * ((red - green) / delta + 4f);
        if (hue < 0f) hue += 360f;
        return (hue, saturation, lightness);
    }

    private static (float Red, float Green, float Blue) HslToRgb(float hue, float saturation, float lightness)
    {
        float chroma = (1f - MathF.Abs(2f * lightness - 1f)) * saturation;
        float intermediateChroma = chroma * (1f - MathF.Abs((hue / 60f) % 2f - 1f));
        float match = lightness - chroma / 2f;
        float redComponent, greenComponent, blueComponent;
        if (hue < 60f)       { redComponent = chroma;             greenComponent = intermediateChroma; blueComponent = 0f; }
        else if (hue < 120f) { redComponent = intermediateChroma; greenComponent = chroma;             blueComponent = 0f; }
        else if (hue < 180f) { redComponent = 0f;                 greenComponent = chroma;             blueComponent = intermediateChroma; }
        else if (hue < 240f) { redComponent = 0f;                 greenComponent = intermediateChroma; blueComponent = chroma; }
        else if (hue < 300f) { redComponent = intermediateChroma; greenComponent = 0f;                 blueComponent = chroma; }
        else                 { redComponent = chroma;             greenComponent = 0f;                 blueComponent = intermediateChroma; }
        return (redComponent + match, greenComponent + match, blueComponent + match);
    }
}
