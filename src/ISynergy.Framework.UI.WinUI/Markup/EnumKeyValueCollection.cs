using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.Globalization.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Markup;

namespace ISynergy.Framework.UI.Markup;

/// <summary>
/// Class EnumCollection.
/// Implements the <see cref="MarkupExtension" />
/// </summary>
/// <seealso cref="MarkupExtension" />
[Bindable]
[MarkupExtensionReturnType(ReturnType = typeof(List<KeyValuePair<int, string>>))]
public partial class EnumKeyValueCollection : MarkupExtension
{
    /// <summary>
    /// Gets or sets the type of the enum.
    /// </summary>
    /// <value>The type of the enum.</value>
    public Type? EnumType { get; set; }

    /// <summary>
    /// Provides the value.
    /// </summary>
    /// <param name="serviceProvider">The service provider.</param>
    /// <returns>A list of <see cref="KeyValuePair{TKey,TValue}"/> with enum integer values and their localized descriptions.</returns>
    /// <remarks>
    /// Reads the values with <see cref="EnumUtility.GetValues(Type)"/>, which does not create an array of the enum
    /// type at run time, so it is safe for trimmed and NativeAOT applications. The enum type itself must be
    /// referenced by the application.
    /// </remarks>
    protected override object ProvideValue(IXamlServiceProvider serviceProvider)
    {
        Argument.IsNotNull(EnumType);

        var list = new List<KeyValuePair<int, string>>();

        if (EnumType!.IsEnum)
        {
            list.AddRange(from item in EnumUtility.GetValues(EnumType) select new KeyValuePair<int, string>(System.Convert.ToInt32(item), GetDescription(item)));
        }

        return list;
    }

    /// <summary>
    /// Gets the description.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>System.String.</returns>
    /// <exception cref="ArgumentNullException">value</exception>
    private static string GetDescription(Enum value)
    {
        Argument.IsNotNull(value);
        return LanguageService.Default.GetString(value.ToString());
    }
}
