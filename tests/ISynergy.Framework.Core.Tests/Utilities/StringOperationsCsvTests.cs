using ISynergy.Framework.Core.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Tests.Utilities;

[TestClass]
public class StringOperationsCsvTests
{
    [TestMethod]
    public void ToCsv_EmbeddedQuotes_AreDoubled()
    {
        var result = StringOperations.ToCsv("a \"b\" c", "d");

        Assert.AreEqual("\"a \"\"b\"\" c\",\"d\"", result);
    }

    [TestMethod]
    [DataRow("=1+1")]
    [DataRow("+1+1")]
    [DataRow("-1+1")]
    [DataRow("@SUM(A1)")]
    public void ToCsv_FormulaLikeItem_IsPrefixed(string item)
    {
        Assert.AreEqual($"\"'{item}\"", StringOperations.ToCsv(item));
    }

    [TestMethod]
    [DataRow("-12.5")]
    [DataRow("+3")]
    [DataRow("-1,000")]
    [DataRow("-1.5E3")]
    [DataRow("")]
    public void ToCsv_NumberOrEmptyItem_IsUnchanged(string item)
    {
        Assert.AreEqual($"\"{item}\"", StringOperations.ToCsv(item));
    }

    [TestMethod]
    public void ToCsv_NeutralizationDisabled_KeepsItemAndStillDoublesQuotes()
    {
        Assert.AreEqual("\"=A1&\"\"x\"\"\"", StringOperations.ToCsv(false, "=A1&\"x\""));
    }
}
