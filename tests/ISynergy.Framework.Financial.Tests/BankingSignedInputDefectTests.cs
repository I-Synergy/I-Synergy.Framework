using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Financial;

[TestClass]
public class BankingSignedInputDefectTests
{
    [TestMethod]
    public void ElevenTest_LeadingPlusSign_ReturnsFalse()
    {
        Assert.IsFalse(Banking.ElevenTest("+50483341"));
    }

    [TestMethod]
    public void ElevenTest_LeadingSpace_ReturnsFalse()
    {
        Assert.IsFalse(Banking.ElevenTest(" 50483341"));
    }
}
