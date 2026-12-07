using ISynergy.Framework.Mathematics.Matrices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Mathematics.Matrices;

[TestClass]
public class GetNumberOfBytesTest
{
    [TestMethod]
    public void GetNumberOfBytes_PrimitiveArray_CountsManagedBytes()
    {
        Assert.AreEqual(12, new int[3].GetNumberOfBytes());
        Assert.AreEqual(5, new bool[5].GetNumberOfBytes());
        Assert.AreEqual(6, new char[3].GetNumberOfBytes());
        Assert.AreEqual(32, new decimal[2].GetNumberOfBytes());
    }

    [TestMethod]
    public void GetNumberOfBytes_MultiDimensionalArray_CountsAllElements()
    {
        Assert.AreEqual(24, new int[2, 3].GetNumberOfBytes());
    }

    [TestMethod]
    public void GetNumberOfBytes_EnumArray_UsesUnderlyingSize()
    {
        Assert.AreEqual(3, new GetNumberOfBytesModes[3].GetNumberOfBytes());
    }

    [TestMethod]
    public void GetNumberOfBytes_StructArray_UsesManagedSize()
    {
        Assert.AreEqual(4, new GetNumberOfBytesFlag[4].GetNumberOfBytes());
        Assert.AreEqual(32, new GetNumberOfBytesPair[2].GetNumberOfBytes());
    }

    [TestMethod]
    public void GetNumberOfBytes_ReferenceTypeArray_ThrowsNotSupported()
    {
        Assert.ThrowsExactly<NotSupportedException>(() => new string[2].GetNumberOfBytes());
    }

    private enum GetNumberOfBytesModes : byte
    {
        None = 0,
        One = 1,
    }

    private struct GetNumberOfBytesFlag
    {
        public bool Flag { get; set; }
    }

    private struct GetNumberOfBytesPair
    {
        public long First { get; set; }
        public long Second { get; set; }
    }
}
