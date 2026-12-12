using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.UI.Converters;
using System.Globalization;

namespace ISynergy.Framework.UI.WPF.Converters;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class EnumToArrayConverterTests
{
    public enum ArrayProbeMode
    {
        ArrayProbeAlpha = 1,
        ArrayProbeBeta = 5
    }

    [TestMethod]
    public void Convert_EnumValue_ReturnsOnePairPerMemberWithItsNumericValueAndDescription()
    {
        var converter = new EnumToArrayConverter();

        var result = (List<KeyValuePair<int, string>>)converter.Convert(ArrayProbeMode.ArrayProbeAlpha, typeof(object), null, CultureInfo.InvariantCulture);

        Assert.HasCount(2, result);
        Assert.AreEqual(1, result[0].Key);
        Assert.AreEqual(LanguageService.Default.GetString(nameof(ArrayProbeMode.ArrayProbeAlpha)), result[0].Value);
        Assert.AreEqual(5, result[1].Key);
        Assert.AreEqual(LanguageService.Default.GetString(nameof(ArrayProbeMode.ArrayProbeBeta)), result[1].Value);
    }

    [TestMethod]
    public void Convert_ValueIsNotAnEnum_ReturnsAnEmptyList()
    {
        var converter = new EnumToArrayConverter();

        var result = (List<KeyValuePair<int, string>>)converter.Convert("text", typeof(object), null, CultureInfo.InvariantCulture);

        Assert.IsEmpty(result);
    }

    [TestMethod]
    public void ConvertBack_Called_ThrowsNotImplementedException()
    {
        var converter = new EnumToArrayConverter();

        Assert.ThrowsExactly<NotImplementedException>(() =>
            converter.ConvertBack(null, typeof(object), null, CultureInfo.InvariantCulture));
    }
}
