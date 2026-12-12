using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Globalization.Services;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ISynergy.Framework.UI.Converters;

/// <summary>
/// Converts an enum value to a boolean for use with radio buttons.
/// The <c>ConverterParameter</c> is the enum member name to compare against.
/// </summary>
public sealed class EnumToBooleanConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString();

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is true && parameter is string name)
            return Enum.Parse(targetType, name);
        return DependencyProperty.UnsetValue;
    }
}

/// <summary>
/// Class EnumToArrayConverter.
/// Implements the <see cref="IValueConverter" />
/// </summary>
/// <seealso cref="IValueConverter" />
public class EnumToArrayConverter : IValueConverter
{
    /// <summary>
    /// Converts the specified value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="targetType">Type of the target.</param>
    /// <param name="parameter">The parameter.</param>
    /// <param name="culture">The language.</param>
    /// <returns>System.Object.</returns>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var list = new List<KeyValuePair<int, string>>();

        if (value is Enum)
        {
            list.AddRange(from item in EnumUtility.GetValues(value.GetType()) select new KeyValuePair<int, string>(System.Convert.ToInt32(item), GetDescription(item)));
        }

        return list;
    }

    /// <summary>
    /// Converts back.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="targetType">Type of the target.</param>
    /// <param name="parameter">The parameter.</param>
    /// <param name="culture">The language.</param>
    /// <returns>System.Object.</returns>
    /// <exception cref="NotImplementedException"></exception>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }

    /// <summary>
    /// Gets the description.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>System.String.</returns>
    /// <exception cref="ArgumentNullException">value</exception>
    public static string GetDescription(Enum value)
    {
        Argument.IsNotNull(nameof(value));
        return LanguageService.Default.GetString(value.ToString());
    }
}

/// <summary>
/// Converts an enum value to its localized description, falling back to the member name.
/// </summary>
public sealed class EnumToDescriptionConverter : IValueConverter
{
    /// <summary>
    /// Converts the specified enum value to its localized description.
    /// </summary>
    /// <param name="value">The enum value.</param>
    /// <param name="targetType">Type of the target.</param>
    /// <param name="parameter">The parameter.</param>
    /// <param name="culture">The culture.</param>
    /// <returns>The localized description, or the original value when it is not an enum.</returns>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Enum enumeration ? enumeration.GetLocalizedDescription() : value;

    /// <summary>
    /// Conversion back is not supported.
    /// </summary>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
