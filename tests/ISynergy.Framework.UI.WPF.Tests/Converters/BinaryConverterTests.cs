using ISynergy.Framework.UI.Converters;
using System.Runtime.InteropServices;

namespace ISynergy.Framework.UI.WPF.Converters;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class BinaryConverterTests
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BlittableProbe
    {
        public int IntValue;
        public short FirstShort;
        public short SecondShort;
        public long LongValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointerProbe
    {
        public nint PointerValue;
        public byte ByteValue;
    }

    [TestMethod]
    public void ToByteArray_BlittableStruct_WritesSixteenBytesInFieldOrderLittleEndian()
    {
        var probe = new BlittableProbe { IntValue = 0x01020304, FirstShort = 0x0506, SecondShort = 0x0708, LongValue = 0x1112131415161718 };

        var bytes = BinaryConverter.ToByteArray(probe);

        Assert.HasCount(16, bytes);
        Assert.AreEqual(0x04, bytes[0]);
        Assert.AreEqual(0x01, bytes[3]);
        Assert.AreEqual(0x06, bytes[4]);
        Assert.AreEqual(0x08, bytes[6]);
        Assert.AreEqual(0x07, bytes[7]);
        Assert.AreEqual(0x18, bytes[8]);
        Assert.AreEqual(0x11, bytes[15]);
    }

    [TestMethod]
    public void FromByteArray_SixteenKnownBytes_ReadsEachField()
    {
        byte[] bytes = [0x04, 0x03, 0x02, 0x01, 0x06, 0x05, 0x08, 0x07, 0x18, 0x17, 0x16, 0x15, 0x14, 0x13, 0x12, 0x11];

        var probe = BinaryConverter.FromByteArray<BlittableProbe>(bytes);

        Assert.AreEqual(0x01020304, probe.IntValue);
        Assert.AreEqual((short)0x0506, probe.FirstShort);
        Assert.AreEqual((short)0x0708, probe.SecondShort);
        Assert.AreEqual(0x1112131415161718, probe.LongValue);
    }

    [TestMethod]
    public void ToThenFromByteArray_BlittableStruct_RoundTripsAllFields()
    {
        var original = new BlittableProbe { IntValue = -42, FirstShort = -7, SecondShort = 300, LongValue = long.MinValue + 5 };

        var restored = BinaryConverter.FromByteArray<BlittableProbe>(BinaryConverter.ToByteArray(original));

        Assert.AreEqual(original.IntValue, restored.IntValue);
        Assert.AreEqual(original.FirstShort, restored.FirstShort);
        Assert.AreEqual(original.SecondShort, restored.SecondShort);
        Assert.AreEqual(original.LongValue, restored.LongValue);
    }

    [TestMethod]
    public void ToThenFromByteArray_StructWithPointerSizedField_RoundTripsAndUsesNativeSize()
    {
        var original = new PointerProbe { PointerValue = (nint)0x1234, ByteValue = 0xAB };

        var bytes = BinaryConverter.ToByteArray(original);
        var restored = BinaryConverter.FromByteArray<PointerProbe>(bytes);

        Assert.AreEqual(IntPtr.Size * 2, bytes.Length);
        Assert.AreEqual(original.PointerValue, restored.PointerValue);
        Assert.AreEqual(original.ByteValue, restored.ByteValue);
    }
}
