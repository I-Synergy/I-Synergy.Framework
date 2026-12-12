using ISynergy.Framework.Core.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Tests.Utilities;

[TestClass]
public class EnumUtilityGetValuesTests
{
    private enum Color { Red = 1, Green = 2, Blue = 3 }

    private enum Signed : sbyte { Negative = -1, Zero = 0, Positive = 1 }

    private enum Big : ulong { Small = 1, Huge = ulong.MaxValue }

    [Flags]
    private enum Permissions { None = 0, Read = 1, Write = 2, ReadWrite = Read | Write }

    private enum Aliased { First = 1, Alias = First, Second = 2 }

    [TestMethod]
    public void GetValues_MatchesEnumGetValues_IncludingOrder()
    {
        Assert.AreSequenceEqual(
            Enum.GetValues<Color>().Cast<Enum>().ToArray(),
            EnumUtility.GetValues(typeof(Color)).ToArray());
    }

    [TestMethod]
    public void GetValues_ReturnsItemsOfTheEnumType()
    {
        Assert.IsTrue(EnumUtility.GetValues(typeof(Color)).All(v => v is Color));
    }

    [TestMethod]
    public void GetValues_SignedAndUnsignedUnderlyingTypes_MatchEnumGetValues()
    {
        Assert.AreSequenceEqual(
            Enum.GetValues<Signed>().Cast<Enum>().ToArray(),
            EnumUtility.GetValues(typeof(Signed)).ToArray());
        Assert.AreSequenceEqual(
            Enum.GetValues<Big>().Cast<Enum>().ToArray(),
            EnumUtility.GetValues(typeof(Big)).ToArray());
    }

    [TestMethod]
    public void GetValues_FlagsAndAliases_MatchEnumGetValues()
    {
        Assert.AreSequenceEqual(
            Enum.GetValues<Permissions>().Cast<Enum>().ToArray(),
            EnumUtility.GetValues(typeof(Permissions)).ToArray());
        Assert.AreSequenceEqual(
            Enum.GetValues<Aliased>().Cast<Enum>().ToArray(),
            EnumUtility.GetValues(typeof(Aliased)).ToArray());
    }

    [TestMethod]
    public void GetValues_NullType_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => EnumUtility.GetValues(null!).ToList());
    }

    [TestMethod]
    public void GetValues_NonEnumType_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => EnumUtility.GetValues(typeof(int)).ToList());
    }
}
