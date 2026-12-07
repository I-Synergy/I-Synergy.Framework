using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.UI.Converters;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.WinUI.Converters;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class EnumConvertersTests
{
    private static readonly int[] ExpectedKeys = [10, 20];

    public enum ConverterRegisteredMode
    {
        ConverterRegisteredAlpha = 1,
        ConverterRegisteredBeta = 2,
        ConverterRegisteredGamma = 3
    }

    public enum ConverterUnregisteredMode
    {
        ConverterUnregisteredAlpha = 10,
        ConverterUnregisteredBeta = 20
    }

    private static readonly string RegisteredName = typeof(ConverterRegisteredMode).FullName!;
    private static readonly string UnregisteredName = typeof(ConverterUnregisteredMode).FullName!;

    [ClassInitialize]
    public static void RegisterEnum(TestContext _) => EnumTypeRegistry.Register<ConverterRegisteredMode>();

    #region EnumToBooleanConverter

    [TestMethod]
    [DataRow(ConverterRegisteredMode.ConverterRegisteredAlpha, "ConverterRegisteredAlpha", true)]
    [DataRow(ConverterRegisteredMode.ConverterRegisteredAlpha, "ConverterRegisteredBeta", false)]
    [DataRow(ConverterRegisteredMode.ConverterRegisteredBeta, "ConverterRegisteredBeta", true)]
    [DataRow(ConverterRegisteredMode.ConverterRegisteredGamma, "ConverterRegisteredGamma", true)]
    [DataRow(ConverterRegisteredMode.ConverterRegisteredGamma, "ConverterRegisteredAlpha", false)]
    public void EnumToBooleanConverter_Convert_ReturnsWhetherValueMatchesParameter(ConverterRegisteredMode value, string parameter, bool expected)
    {
        var converter = new EnumToBooleanConverter { EnumType = RegisteredName };

        var result = converter.Convert(value, typeof(bool), parameter, string.Empty);

        Assert.AreEqual(expected, result);
    }

    [TestMethod]
    public void EnumToBooleanConverter_Convert_EnumTypeNotRegisteredButValueIsThatEnum_ResolvesFromTheValue()
    {
        var converter = new EnumToBooleanConverter { EnumType = UnregisteredName };

        var result = (bool)converter.Convert(ConverterUnregisteredMode.ConverterUnregisteredBeta, typeof(bool), "ConverterUnregisteredBeta", string.Empty);

        Assert.IsTrue(result);
    }

    [TestMethod]
    public void EnumToBooleanConverter_Convert_EnumTypeEmpty_ThrowsArgumentException()
    {
        var converter = new EnumToBooleanConverter();

        Assert.ThrowsExactly<ArgumentException>(() =>
            converter.Convert(ConverterRegisteredMode.ConverterRegisteredAlpha, typeof(bool), "ConverterRegisteredAlpha", string.Empty));
    }

    [TestMethod]
    public void EnumToBooleanConverter_Convert_EnumTypeUnknown_ThrowsArgumentException()
    {
        var converter = new EnumToBooleanConverter { EnumType = "Not.A.Registered.Enum" };

        Assert.ThrowsExactly<ArgumentException>(() =>
            converter.Convert(ConverterRegisteredMode.ConverterRegisteredAlpha, typeof(bool), "ConverterRegisteredAlpha", string.Empty));
    }

    [TestMethod]
    public void EnumToBooleanConverter_Convert_ParameterIsNotAString_ThrowsArgumentException()
    {
        var converter = new EnumToBooleanConverter { EnumType = RegisteredName };

        Assert.ThrowsExactly<ArgumentException>(() =>
            converter.Convert(ConverterRegisteredMode.ConverterRegisteredAlpha, typeof(bool), 1, string.Empty));
    }

    [TestMethod]
    public void EnumToBooleanConverter_Convert_ValueIsNotADefinedMember_ThrowsArgumentException()
    {
        var converter = new EnumToBooleanConverter { EnumType = RegisteredName };

        Assert.ThrowsExactly<ArgumentException>(() =>
            converter.Convert((ConverterRegisteredMode)99, typeof(bool), "ConverterRegisteredAlpha", string.Empty));
    }

    [TestMethod]
    public void EnumToBooleanConverter_Convert_ValueIsNullAndTypeIsRegistered_ThrowsArgumentNullException()
    {
        var converter = new EnumToBooleanConverter { EnumType = RegisteredName };

        Assert.ThrowsExactly<ArgumentNullException>(() =>
            converter.Convert(null!, typeof(bool), "ConverterRegisteredAlpha", string.Empty));
    }

    [TestMethod]
    public void EnumToBooleanConverter_Convert_ParameterIsNotAMemberName_ThrowsArgumentException()
    {
        var converter = new EnumToBooleanConverter { EnumType = RegisteredName };

        Assert.ThrowsExactly<ArgumentException>(() =>
            converter.Convert(ConverterRegisteredMode.ConverterRegisteredAlpha, typeof(bool), "Missing", string.Empty));
    }

    [TestMethod]
    [DataRow("ConverterRegisteredAlpha", ConverterRegisteredMode.ConverterRegisteredAlpha)]
    [DataRow("ConverterRegisteredBeta", ConverterRegisteredMode.ConverterRegisteredBeta)]
    [DataRow("ConverterRegisteredGamma", ConverterRegisteredMode.ConverterRegisteredGamma)]
    public void EnumToBooleanConverter_ConvertBack_ReturnsTheNamedEnumValue(string parameter, ConverterRegisteredMode expected)
    {
        var converter = new EnumToBooleanConverter { EnumType = RegisteredName };

        var result = converter.ConvertBack(true, typeof(ConverterRegisteredMode), parameter, string.Empty);

        Assert.AreEqual(expected, result);
    }

    [TestMethod]
    public void EnumToBooleanConverter_ConvertBack_NullableTargetType_ReturnsTheNamedEnumValue()
    {
        var converter = new EnumToBooleanConverter { EnumType = RegisteredName };

        var result = converter.ConvertBack(true, typeof(ConverterRegisteredMode?), "ConverterRegisteredBeta", string.Empty);

        Assert.AreEqual(ConverterRegisteredMode.ConverterRegisteredBeta, result);
    }

    [TestMethod]
    public void EnumToBooleanConverter_ConvertBack_EnumTypeNotRegisteredButTargetIsThatEnum_ResolvesFromTheTarget()
    {
        var converter = new EnumToBooleanConverter { EnumType = UnregisteredName };

        var result = converter.ConvertBack(true, typeof(ConverterUnregisteredMode), "ConverterUnregisteredAlpha", string.Empty);

        Assert.AreEqual(ConverterUnregisteredMode.ConverterUnregisteredAlpha, result);
    }

    [TestMethod]
    public void EnumToBooleanConverter_ConvertBack_EnumTypeUnknown_ThrowsArgumentExceptionNamingTheParameter()
    {
        var converter = new EnumToBooleanConverter { EnumType = "Not.A.Registered.Enum" };

        var exception = Assert.ThrowsExactly<ArgumentException>(() =>
            converter.ConvertBack(true, typeof(int), "Alpha", string.Empty));

        Assert.AreEqual("parameter", exception.ParamName);
    }

    [TestMethod]
    public void EnumToBooleanConverter_ConvertBack_ParameterIsNotAString_ThrowsArgumentException()
    {
        var converter = new EnumToBooleanConverter { EnumType = RegisteredName };

        Assert.ThrowsExactly<ArgumentException>(() =>
            converter.ConvertBack(true, typeof(ConverterRegisteredMode), 1, string.Empty));
    }

    #endregion

    #region EnumToStringConverter

    [TestMethod]
    [DataRow(ConverterUnregisteredMode.ConverterUnregisteredAlpha, "ConverterUnregisteredAlpha")]
    [DataRow(ConverterUnregisteredMode.ConverterUnregisteredBeta, "ConverterUnregisteredBeta")]
    public void EnumToStringConverter_Convert_NoParameter_ReturnsTheMemberNameOfAnUnregisteredEnum(ConverterUnregisteredMode value, string expected)
    {
        var converter = new EnumToStringConverter();

        var result = converter.Convert(value, typeof(string), null!, string.Empty);

        Assert.AreEqual(expected, result);
    }

    [TestMethod]
    public void EnumToStringConverter_Convert_ParameterIsTheEnumType_ReturnsTheDescription()
    {
        var converter = new EnumToStringConverter();

        var result = converter.Convert(ConverterRegisteredMode.ConverterRegisteredBeta, typeof(string), typeof(ConverterRegisteredMode), string.Empty);

        Assert.AreEqual("ConverterRegisteredBeta", result);
    }

    [TestMethod]
    public void EnumToStringConverter_Convert_ParameterIsTheRegisteredTypeName_ReturnsTheDescription()
    {
        var converter = new EnumToStringConverter();

        var result = converter.Convert(ConverterRegisteredMode.ConverterRegisteredGamma, typeof(string), RegisteredName, string.Empty);

        Assert.AreEqual("ConverterRegisteredGamma", result);
    }

    [TestMethod]
    public void EnumToStringConverter_Convert_ParameterIsAnUnknownTypeName_FallsBackToTheValueType()
    {
        var converter = new EnumToStringConverter();

        var result = converter.Convert(ConverterUnregisteredMode.ConverterUnregisteredBeta, typeof(string), "Not.A.Registered.Enum", string.Empty);

        Assert.AreEqual("ConverterUnregisteredBeta", result);
    }

    [TestMethod]
    public void EnumToStringConverter_ConvertBack_ThrowsNotImplementedException()
    {
        var converter = new EnumToStringConverter();

        Assert.ThrowsExactly<NotImplementedException>(() =>
            converter.ConvertBack("x", typeof(ConverterRegisteredMode), null!, string.Empty));
    }

    #endregion

    #region EnumToDescriptionConverter

    [TestMethod]
    [DataRow(ConverterRegisteredMode.ConverterRegisteredAlpha, "ConverterRegisteredAlpha")]
    [DataRow(ConverterRegisteredMode.ConverterRegisteredBeta, "ConverterRegisteredBeta")]
    [DataRow(ConverterRegisteredMode.ConverterRegisteredGamma, "ConverterRegisteredGamma")]
    public void EnumToDescriptionConverter_Convert_Enum_ReturnsTheDescription(ConverterRegisteredMode value, string expected)
    {
        var converter = new EnumToDescriptionConverter();

        var result = converter.Convert(value, typeof(string), null!, string.Empty);

        Assert.AreEqual(expected, result);
    }

    [TestMethod]
    public void EnumToDescriptionConverter_Convert_NotAnEnum_ReturnsTheValueUnchanged()
    {
        var converter = new EnumToDescriptionConverter();
        var value = new object();

        var result = converter.Convert(value, typeof(string), null!, string.Empty);

        Assert.AreSame(value, result);
    }

    [TestMethod]
    public void EnumToDescriptionConverter_ConvertBack_ThrowsNotImplementedException()
    {
        var converter = new EnumToDescriptionConverter();

        Assert.ThrowsExactly<NotImplementedException>(() =>
            converter.ConvertBack("x", typeof(ConverterRegisteredMode), null!, string.Empty));
    }

    #endregion

    #region EnumToIntegerConverter

    [TestMethod]
    [DataRow("text")]
    [DataRow(null)]
    public void EnumToIntegerConverter_Convert_NotAnEnum_ReturnsZero(object? value)
    {
        var converter = new EnumToIntegerConverter();

        var result = converter.Convert(value!, typeof(int), null!, string.Empty);

        Assert.AreEqual(0, result);
    }

    [TestMethod]
    [DataRow("text")]
    [DataRow(null)]
    public void EnumToIntegerConverter_ConvertBack_NotAnInteger_ReturnsNull(object? value)
    {
        var converter = new EnumToIntegerConverter();

        var result = converter.ConvertBack(value!, typeof(ConverterRegisteredMode), null!, string.Empty);

        Assert.IsNull(result);
    }

    [TestMethod]
    public void EnumToIntegerConverter_ConvertBack_IdWithoutMember_ReturnsTheUndefinedEnumValue()
    {
        var converter = new EnumToIntegerConverter();

        var result = converter.ConvertBack(99, typeof(ConverterRegisteredMode), null!, string.Empty);

        Assert.AreEqual((ConverterRegisteredMode)99, result);
    }

    #endregion

    #region EnumToArrayConverter

    [TestMethod]
    public void EnumToArrayConverter_Convert_Enum_ReturnsAnEntryPerMemberWithItsInteger()
    {
        var converter = new EnumToArrayConverter();

        var result = (List<KeyValuePair<int, string>>)converter.Convert(ConverterUnregisteredMode.ConverterUnregisteredAlpha, typeof(object), null!, string.Empty);

        Assert.AreSequenceEqual(ExpectedKeys, result.Select(item => item.Key));
    }

    [TestMethod]
    public void EnumToArrayConverter_Convert_Enum_ReturnsTheDescriptionOfEachMember()
    {
        var converter = new EnumToArrayConverter();

        var result = (List<KeyValuePair<int, string>>)converter.Convert(ConverterUnregisteredMode.ConverterUnregisteredBeta, typeof(object), null!, string.Empty);

        Assert.AreSequenceEqual(
            new[] { EnumToArrayConverter.GetDescription(ConverterUnregisteredMode.ConverterUnregisteredAlpha), EnumToArrayConverter.GetDescription(ConverterUnregisteredMode.ConverterUnregisteredBeta) },
            result.Select(item => item.Value));
    }

    [TestMethod]
    public void EnumToArrayConverter_Convert_NotAnEnum_ReturnsAnEmptyList()
    {
        var converter = new EnumToArrayConverter();

        var result = (List<KeyValuePair<int, string>>)converter.Convert("text", typeof(object), null!, string.Empty);

        Assert.IsEmpty(result);
    }

    [TestMethod]
    public void EnumToArrayConverter_ConvertBack_ThrowsNotImplementedException()
    {
        var converter = new EnumToArrayConverter();

        Assert.ThrowsExactly<NotImplementedException>(() =>
            converter.ConvertBack(new object(), typeof(ConverterRegisteredMode), null!, string.Empty));
    }

    [TestMethod]
    public void EnumToArrayConverter_GetDescription_Null_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => EnumToArrayConverter.GetDescription(null!));
    }

    [TestMethod]
    public void EnumToArrayConverter_GetDescription_UnknownResourceKey_ReturnsTheKeyInBrackets()
    {
        var result = EnumToArrayConverter.GetDescription(ConverterUnregisteredMode.ConverterUnregisteredAlpha);

        Assert.AreEqual("[ConverterUnregisteredAlpha]", result);
    }

    #endregion
}
