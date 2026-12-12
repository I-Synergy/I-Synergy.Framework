using Microsoft.Maui.Controls.Xaml;
using ISynergy.Framework.Globalization.Services;
using System.ComponentModel;

namespace ISynergy.Framework.UI.Markup;

/// <summary>
/// Class LanguageResource.
/// Implements the <see cref="IMarkupExtension" />
/// </summary>
/// <seealso cref="IMarkupExtension" />
/// <remarks>
/// The string is looked up once, when the XAML is loaded, and does not change afterwards. Use it for text that is
/// set once, or where a plain string is required (converter properties, <c>Setter</c> values). For text that must
/// follow a runtime language change, use <see cref="LocalizedStringsExtension"/> (<c>{m:LocalizedStrings Key=...}</c>),
/// which binds to the localized value and refreshes when the culture changes.
/// </remarks>
[Bindable(BindableSupport.Yes)]
[ContentProperty(nameof(Key))]
[AcceptEmptyServiceProvider]
public class GetStringExtension : IMarkupExtension<string>
{
    /// <summary>
    /// Gets or sets the key.
    /// </summary>
    /// <value>The key.</value>
    public required string Key { get; set; }

    public GetStringExtension()
        : base()
    {
    }

    public GetStringExtension(string key)
        : this()
    {
        Key = key;
    }

    public string ProvideValue(IServiceProvider serviceProvider)
    {
        if (!string.IsNullOrEmpty(Key))
        {
            return LanguageService.Default.GetString(Key);
        }

        return $"[{Key}]";
    }

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) =>
        (this as IMarkupExtension<string>).ProvideValue(serviceProvider);
}
