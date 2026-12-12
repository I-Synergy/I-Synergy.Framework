namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// An application-specific settings type. It has no framework metadata, so it is stored only through
/// <see cref="SmokeAppJsonContext"/>.
/// </summary>
public sealed class SmokeAppInfo
{
    /// <summary>Gets or sets the name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the level.</summary>
    public int Level { get; set; }
}
