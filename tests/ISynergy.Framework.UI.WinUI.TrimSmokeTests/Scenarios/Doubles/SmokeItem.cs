namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// An item shown in the selection views.
/// </summary>
public sealed class SmokeItem
{
    /// <summary>
    /// Gets or sets the display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <inheritdoc />
    public override string ToString() => Name;
}
