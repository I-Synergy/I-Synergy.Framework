namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// Preferences that the scenarios save as JSON and read back.
/// </summary>
public sealed class SmokePreferences
{
    /// <summary>
    /// Gets or sets the language.
    /// </summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the window is full screen.
    /// </summary>
    public bool IsFullscreen { get; set; }

    /// <summary>
    /// Gets or sets the number of decimals.
    /// </summary>
    public int Decimals { get; set; }
}
