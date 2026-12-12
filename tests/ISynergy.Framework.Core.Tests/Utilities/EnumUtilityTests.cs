using ISynergy.Framework.Core.Exceptions;
using ISynergy.Framework.Core.Utilities;
using System.Runtime.Serialization;

namespace ISynergy.Framework.Core.Tests.Utilities;

[TestClass]
public class EnumUtilityTests
{
    private enum Level
    {
        [EnumMember(Value = "lo")]
        Low = 1,

        [EnumMember(Value = "hi")]
        High = 2,
    }

    [Flags]
    private enum Rights
    {
        None = 0,
        Read = 1,
        Write = 2,
        ReadWrite = Read | Write,
        Execute = 4,
    }

    [TestMethod]
    public void ThrowIfUndefined_DefinedValue_DoesNotThrow()
    {
        UnexpectedEnumValueException? thrown = null;

        try
        {
            EnumUtility.ThrowIfUndefined(typeof(Level), Level.Low);
            EnumUtility.ThrowIfUndefined(typeof(Level), 2);
        }
        catch (UnexpectedEnumValueException ex)
        {
            thrown = ex;
        }

        Assert.IsNull(thrown);
    }

    [TestMethod]
    public void ThrowIfUndefined_UndefinedValue_ThrowsUnexpectedEnumValueException()
    {
        Assert.ThrowsExactly<UnexpectedEnumValueException>(() => EnumUtility.ThrowIfUndefined(typeof(Level), 99));
    }

    [TestMethod]
    public void TryToEnum_MatchingEnumMemberValue_ReturnsTrueAndTheMember()
    {
        var found = EnumUtility.TryToEnum<Level>("hi", out var level);

        Assert.IsTrue(found);
        Assert.AreEqual(Level.High, level);
    }

    [TestMethod]
    public void TryToEnum_UnknownValue_ReturnsFalseAndDefault()
    {
        var found = EnumUtility.TryToEnum<Level>("medium", out var level);

        Assert.IsFalse(found);
        Assert.AreEqual(default(Level), level);
    }

    [TestMethod]
    public void GetUniqueFlags_CombinedValue_ReturnsOnlySingleBitFlagsThatAreSet()
    {
        var flags = (Rights.Read | Rights.Execute).GetUniqueFlags().ToList();

        Assert.AreSequenceEqual(new Enum[] { Rights.Read, Rights.Execute }, flags);
    }

    [TestMethod]
    public void GetUniqueFlags_CompositeMember_IsNotReturned()
    {
        var flags = Rights.ReadWrite.GetUniqueFlags().ToList();

        Assert.AreSequenceEqual(new Enum[] { Rights.Read, Rights.Write }, flags);
    }

    [TestMethod]
    public void GetUniqueFlags_NoneValue_ReturnsNothing()
    {
        Assert.IsEmpty(Rights.None.GetUniqueFlags().ToList());
    }
}
