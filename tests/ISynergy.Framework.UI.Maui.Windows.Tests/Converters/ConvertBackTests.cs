using ISynergy.Framework.UI.Converters;
using Microsoft.Maui.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.ComponentModel;
using System.Globalization;

namespace ISynergy.Framework.UI.Maui.Converters;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class ConvertBackTests
{
    private static object? Back(IValueConverter converter, object? value, object? parameter = null) =>
        converter.ConvertBack(value, typeof(object), parameter, CultureInfo.InvariantCulture);

    [TestMethod]
    public void ReadOnlyConverters_ConvertBack_ReturnsUnsetValue()
    {
        IValueConverter[] converters =
        [
            new StringFormatConverter(),
            new StringToVisibilityConverter(),
            new StringToEnabledConverter(),
            new StringToInvertEnabledConverter(),
            new StringToColorConverter(),
            new StringToUriConverter(),
            new UriToImageSourceConverter(),
            new StringToColorBrushConverter(),
            new StringToGeometryConverter()
        ];

        foreach (var converter in converters)
            Assert.AreSame(BindableProperty.UnsetValue, Back(converter, "x"), converter.GetType().Name);
    }

    [TestMethod]
    public void StringToBoolean_ConvertBack_UncheckedReturnsUnsetValue_CheckedReturnsParameter()
    {
        var converter = new StringToBooleanConverter();

        Assert.AreSame(BindableProperty.UnsetValue, Back(converter, false, "red"));
        Assert.AreEqual("red", Back(converter, true, "red"));
    }

    [TestMethod]
    public void EnumToBoolean_ConvertBack_UncheckedReturnsUnsetValue()
    {
        Assert.AreSame(BindableProperty.UnsetValue, Back(new EnumToBooleanConverter { EnumType = typeof(DayOfWeek) }, false, "Anything"));
    }

    public sealed partial class Source : INotifyPropertyChanged
    {
        private string _value = "red";

        public int Writes { get; private set; }

        public string Value
        {
            get => _value;
            set
            {
                _value = value;
                Writes++;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed partial class Target : BindableObject
    {
        public static readonly BindableProperty FlagProperty =
            BindableProperty.Create(nameof(Flag), typeof(bool), typeof(Target), false, BindingMode.TwoWay);

        public bool Flag
        {
            get => (bool)GetValue(FlagProperty);
            set => SetValue(FlagProperty, value);
        }
    }

    // The reason ConvertBack returns UnsetValue: unchecking a radio-style control must not write to the source.
    [TestMethod]
    public void UncheckingThroughATwoWayBinding_LeavesTheSourceUntouched() => WinUiTestHost.Run(() =>
    {
        var source = new Source();
        var target = new Target { BindingContext = source };
        target.SetBinding(Target.FlagProperty, static (Source s) => s.Value, BindingMode.TwoWay,
            converter: new StringToBooleanConverter(), converterParameter: "red");
        Assert.IsTrue(target.Flag);
        // Establishing the two-way binding echoes the checked value back once.
        var writesAfterBinding = source.Writes;

        target.Flag = false;

        Assert.AreEqual("red", source.Value);
        Assert.AreEqual(writesAfterBinding, source.Writes);
    });
}
