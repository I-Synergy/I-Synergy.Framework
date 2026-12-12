using ISynergy.Framework.UI.Markup;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// Exposes the markup extension's value for a given enum type. <c>ProvideValue</c> does not use the service provider,
/// so it is called without one, the same way the XAML parser calls it for <c>{m:EnumCollection}</c>.
/// </summary>
public sealed partial class EnumCollectionProbe : EnumCollection
{
    /// <summary>
    /// Returns the value the markup extension provides for <see cref="EnumCollection.EnumType"/>.
    /// </summary>
    public object Provide() => ProvideValue(null!);
}
