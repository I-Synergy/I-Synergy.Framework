using ISynergy.Framework.UI.Markup;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// Exposes the value of the <c>{m:LanguageResource}</c> markup extension for a key.
/// </summary>
public sealed partial class LanguageResourceProbe : LanguageResource
{
    /// <summary>
    /// Returns the localized string the markup extension provides for <see cref="LanguageResource.Key"/>.
    /// </summary>
    public object Provide() => ProvideValue();
}
