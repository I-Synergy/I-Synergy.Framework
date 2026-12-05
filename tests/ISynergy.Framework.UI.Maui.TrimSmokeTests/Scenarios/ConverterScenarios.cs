using ISynergy.Framework.UI.Converters;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using Microsoft.Maui.Controls;
using System.Globalization;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Scenarios for converters: forward conversion, and <c>ConvertBack</c> returning <see cref="BindableProperty.UnsetValue"/>
/// where a value cannot be converted back (the replacement for <c>Binding.DoNothing</c>).
/// </summary>
public static class ConverterScenarios
{
    /// <summary>
    /// Returns the converter scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Converters: read-only converters return UnsetValue from ConvertBack", false, ReadOnlyConvertBackAsync);
        yield return new SmokeScenario("Converters: StringToBooleanConverter converts both ways", false, StringToBooleanAsync);
        yield return new SmokeScenario("Converters: EnumToBooleanConverter ConvertBack returns UnsetValue when unchecked", false, EnumToBooleanAsync);
        yield return new SmokeScenario("Converters: BooleanNegationConverter inverts the value", false, NegationAsync);
    }

    private static object? Back(IValueConverter converter, object? value, object? parameter = null) =>
        converter.ConvertBack(value, typeof(object), parameter, CultureInfo.InvariantCulture);

    private static Task<string> ReadOnlyConvertBackAsync()
    {
        IValueConverter[] converters =
        [
            new StringFormatConverter(),
            new StringToVisibilityConverter(),
            new StringToEnabledConverter(),
        ];

        foreach (var converter in converters)
            SmokeAssert.True(ReferenceEquals(BindableProperty.UnsetValue, Back(converter, "x")), $"{converter.GetType().Name}.ConvertBack");

        return Task.FromResult($"{converters.Length} converters return UnsetValue");
    }

    private static Task<string> StringToBooleanAsync()
    {
        var converter = new StringToBooleanConverter();
        var forward = converter.Convert("red", typeof(bool), "red", CultureInfo.InvariantCulture);
        SmokeAssert.Equal<object?>(true, forward, "Convert with matching parameter");
        SmokeAssert.True(ReferenceEquals(BindableProperty.UnsetValue, Back(converter, false, "red")), "ConvertBack(false) is UnsetValue");
        SmokeAssert.Equal<object?>("red", Back(converter, true, "red"), "ConvertBack(true) returns the parameter");
        return Task.FromResult($"forward={forward}, back(true)='red'");
    }

    private static Task<string> EnumToBooleanAsync()
    {
        var converter = new EnumToBooleanConverter { EnumType = typeof(SmokeStatus) };
        SmokeAssert.True(ReferenceEquals(BindableProperty.UnsetValue, Back(converter, false, "Active")), "EnumToBoolean ConvertBack(false) is UnsetValue");
        SmokeAssert.Equal<object?>(SmokeStatus.Active, Back(converter, true, "Active"), "EnumToBoolean ConvertBack(true)");
        return Task.FromResult("UnsetValue when unchecked, Active when checked");
    }

    private static Task<string> NegationAsync()
    {
        var converted = new BooleanNegationConverter().Convert(true, typeof(bool), null, CultureInfo.InvariantCulture);
        SmokeAssert.Equal<object?>(false, converted, "BooleanNegationConverter(true)");
        return Task.FromResult($"negated={converted}");
    }
}
