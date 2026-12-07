using ISynergy.Framework.Core.Base;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// Holds a <see cref="SmokeIdentityModel"/> so that assignments go through <c>SetValue</c>.
/// </summary>
public sealed partial class SmokeIdentityHolder : ObservableClass
{
    /// <summary>
    /// Gets or sets the held model.
    /// </summary>
    public SmokeIdentityModel? Item
    {
        get => GetValue<SmokeIdentityModel?>();
        set => SetValue(value);
    }
}
