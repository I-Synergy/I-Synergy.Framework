using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Physics.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Physics.Tests.Extensions;

[TestClass]
public class EnumExtensionsTests
{
    public enum SymbolTestUnits
    {
        [Symbol("m")]
        Metre,

        Plain
    }

    [TestMethod]
    public void GetSymbol_EnumMemberWithSymbolAttribute_ReturnsSymbol()
    {
        Assert.AreEqual("m", SymbolTestUnits.Metre.GetSymbol());
    }

    [TestMethod]
    public void GetSymbol_EnumMemberWithoutSymbolAttribute_ReturnsToString()
    {
        Assert.AreEqual("Plain", SymbolTestUnits.Plain.GetSymbol());
    }
}
