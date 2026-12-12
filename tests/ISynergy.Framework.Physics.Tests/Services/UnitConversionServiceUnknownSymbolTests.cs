using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Physics.Services.Tests;

[TestClass]
public class UnitConversionServiceUnknownSymbolTests
{
    [TestMethod]
    public void Convert_UnknownSourceSymbol_ThrowsArgumentException()
    {
        var service = new UnitConversionService();

        Assert.ThrowsExactly<ArgumentException>(() => service.Convert("no-such-unit", 1, "m"));
    }

    [TestMethod]
    public void Convert_UnknownTargetSymbol_ThrowsArgumentException()
    {
        var service = new UnitConversionService();

        Assert.ThrowsExactly<ArgumentException>(() => service.Convert("m", 1, "no-such-unit"));
    }
}
