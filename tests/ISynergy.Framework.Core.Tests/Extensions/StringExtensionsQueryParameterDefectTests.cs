using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class StringExtensionsQueryParameterDefectTests
{
    [TestMethod]
    public void ExtractQueryParameter_ValueWithTrailingPadding_KeepsPadding()
    {
        var value = "?token=abc==".ExtractQueryParameter("token");

        Assert.AreEqual("abc==", value);
    }

    [TestMethod]
    public void ExtractQueryParameter_ValueWithInnerEquals_ReturnsWholeValue()
    {
        var value = "?expr=a=b=c".ExtractQueryParameter("expr");

        Assert.AreEqual("a=b=c", value);
    }
}
