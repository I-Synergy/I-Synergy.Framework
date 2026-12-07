using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace ISynergy.Framework.Mathematics.Common;

[TestClass]
public class ElementSizeTest
{
    [TestMethod]
    public void Of_Primitives_MatchesManagedSize()
    {
        Assert.AreEqual(sizeof(byte), ElementSize.Of(typeof(byte)));
        Assert.AreEqual(sizeof(sbyte), ElementSize.Of(typeof(sbyte)));
        Assert.AreEqual(sizeof(short), ElementSize.Of(typeof(short)));
        Assert.AreEqual(sizeof(ushort), ElementSize.Of(typeof(ushort)));
        Assert.AreEqual(sizeof(int), ElementSize.Of(typeof(int)));
        Assert.AreEqual(sizeof(uint), ElementSize.Of(typeof(uint)));
        Assert.AreEqual(sizeof(long), ElementSize.Of(typeof(long)));
        Assert.AreEqual(sizeof(ulong), ElementSize.Of(typeof(ulong)));
        Assert.AreEqual(sizeof(float), ElementSize.Of(typeof(float)));
        Assert.AreEqual(sizeof(double), ElementSize.Of(typeof(double)));
        Assert.AreEqual(sizeof(decimal), ElementSize.Of(typeof(decimal)));
        Assert.AreEqual(Unsafe.SizeOf<Half>(), ElementSize.Of(typeof(Half)));
    }

    [TestMethod]
    public void Of_BoolAndChar_UseManagedSizesNotMarshalSizes()
    {
        // Buffer.BlockCopy counts managed bytes: bool[] is 1 byte per element and char[] is 2.
        Assert.AreEqual(1, ElementSize.Of(typeof(bool)));
        Assert.AreEqual(2, ElementSize.Of(typeof(char)));
        Assert.AreEqual(Unsafe.SizeOf<bool>(), ElementSize.Of(typeof(bool)));
        Assert.AreEqual(Unsafe.SizeOf<char>(), ElementSize.Of(typeof(char)));
    }

    [TestMethod]
    public void Of_Decimal_Is16Bytes()
    {
        Assert.AreEqual(16, ElementSize.Of(typeof(decimal)));
    }

    [TestMethod]
    public void Of_Half_Is2Bytes()
    {
        Assert.AreEqual(2, ElementSize.Of(typeof(Half)));
    }

    [TestMethod]
    public void Of_Enum_IsSizeOfUnderlyingType()
    {
        Assert.AreEqual(1, ElementSize.Of(typeof(ElementSizeModes)));
        Assert.AreEqual(4, ElementSize.Of(typeof(ElementSizeLevels)));
    }

    [TestMethod]
    public void Of_Struct_MatchesManagedSize()
    {
        Assert.AreEqual(8, ElementSize.Of(typeof(TwoIntegers)));
        Assert.AreEqual(Unsafe.SizeOf<TwoIntegers>(), ElementSize.Of(typeof(TwoIntegers)));
    }

    [TestMethod]
    public void Of_StructWithOneBool_IsOneByte_NotMarshalSize()
    {
        // The managed size of a struct holding one bool is 1. Marshal.SizeOf reports 4 for the same type.
        Assert.AreEqual(1, ElementSize.Of(typeof(OneBoolean)));
        Assert.AreEqual(Unsafe.SizeOf<OneBoolean>(), ElementSize.Of(typeof(OneBoolean)));
    }

    [TestMethod]
    public void Of_Complex_IsTwoDoubles()
    {
        Assert.AreEqual(2 * sizeof(double), ElementSize.Of(typeof(Complex)));
    }

    [TestMethod]
    public void Of_ReferenceType_ThrowsNotSupported()
    {
        Assert.ThrowsExactly<NotSupportedException>(() => ElementSize.Of(typeof(string)));
        Assert.ThrowsExactly<NotSupportedException>(() => ElementSize.Of(typeof(object)));
    }

    [TestMethod]
    public void Of_Null_ThrowsArgumentNull()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ElementSize.Of(null!));
    }

    private enum ElementSizeModes : byte
    {
        None = 0,
        One = 1,
    }

    private enum ElementSizeLevels
    {
        None = 0,
        One = 1,
    }

    private struct TwoIntegers
    {
        public int First { get; set; }
        public int Second { get; set; }
    }

    private struct OneBoolean
    {
        public bool Flag { get; set; }
    }
}

[TestClass]
public class ConstantsTest
{
    [TestMethod]
    public void OneAndZero_ForNumericTypes_AreExact()
    {
        Assert.AreEqual(1d, Constants.One<double>());
        Assert.AreEqual(0d, Constants.Zero<double>());
        Assert.AreEqual(1f, Constants.One<float>());
        Assert.AreEqual(1, Constants.One<int>());
        Assert.AreEqual(1L, Constants.One<long>());
        Assert.AreEqual(1m, Constants.One<decimal>());
        Assert.AreEqual((byte)1, Constants.One<byte>());
        Assert.AreEqual((short)0, Constants.Zero<short>());
        Assert.AreEqual((Half)1, Constants.One<Half>());
        Assert.AreEqual(new Complex(1, 0), Constants.One<Complex>());
        Assert.AreEqual(Complex.Zero, Constants.Zero<Complex>());
    }

    [TestMethod]
    public void One_ForNullableAndConvertibleTypes_Works()
    {
        Assert.AreEqual((int?)1, Constants.One<int?>());
        Assert.AreEqual(1d, Constants.One<double?>());
        Assert.AreEqual("1", Constants.One<string>());
    }

    [TestMethod]
    public void One_ForUnsupportedType_Throws()
    {
        Assert.ThrowsExactly<NotSupportedException>(() => Constants.One<Guid>().ToString());
    }
}
