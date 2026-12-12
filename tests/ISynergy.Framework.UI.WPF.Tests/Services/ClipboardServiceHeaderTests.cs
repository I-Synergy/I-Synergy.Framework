using ISynergy.Framework.UI.Services;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ISynergy.Framework.UI.WPF.Services;

/// <summary>
/// Covers the private DIB and BMP header structures used by ClipboardService through reflection.
/// The clipboard itself is never read, so these tests need no window and no STA thread.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
[RequiresUnreferencedCode("Reflects over private nested header structures of ClipboardService.")]
[RequiresDynamicCode("Marshals private nested header structures of ClipboardService through reflection.")]
public class ClipboardServiceHeaderTests
{
    private const BindingFlags AnyStatic = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const BindingFlags AnyInstance = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    private static Type ClipboardType => typeof(ClipboardService);

    private static Type NestedType(string name) =>
        ClipboardType.GetNestedType(name, BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"{name} nested type not found.");

    [TestMethod]
    public void BitmapFileHeader_Layout_IsFourteenBytesWithPackTwo()
    {
        var type = NestedType("BitmapFileHeader");

        Assert.AreEqual(14, Marshal.SizeOf(type));
        Assert.AreEqual(2, Marshal.OffsetOf(type, "bfSize").ToInt32());
        Assert.AreEqual(10, Marshal.OffsetOf(type, "bfOffBits").ToInt32());
    }

    [TestMethod]
    public void BitmapFileHeader_Serialized_StartsWithBMAndWritesFieldsLittleEndian()
    {
        var type = NestedType("BitmapFileHeader");
        var header = Activator.CreateInstance(type)!;
        SetField(header, "bfType", (short)0x4d42);
        SetField(header, "bfSize", 70);
        SetField(header, "bfReserved1", (short)0);
        SetField(header, "bfReserved2", (short)0);
        SetField(header, "bfOffBits", 54);

        var toByteArray = typeof(ISynergy.Framework.UI.Converters.BinaryConverter).GetMethod("ToByteArray", AnyStatic)!.MakeGenericMethod(type);
        var bytes = (byte[])toByteArray.Invoke(null, [header])!;

        Assert.HasCount(14, bytes);
        Assert.AreEqual((byte)'B', bytes[0]);
        Assert.AreEqual((byte)'M', bytes[1]);
        Assert.AreEqual(70, bytes[2]);
        Assert.AreEqual(0, bytes[3]);
        Assert.AreEqual(0, bytes[4]);
        Assert.AreEqual(0, bytes[5]);
        Assert.AreEqual(0, bytes[6]);
        Assert.AreEqual(0, bytes[7]);
        Assert.AreEqual(0, bytes[8]);
        Assert.AreEqual(0, bytes[9]);
        Assert.AreEqual(54, bytes[10]);
    }

    [TestMethod]
    public void BitmapInfoHeader_Layout_IsFortyBytesWithDocumentedOffsets()
    {
        var type = NestedType("BitmapInfoHeader");

        Assert.AreEqual(40, Marshal.SizeOf(type));
        Assert.AreEqual(12, Marshal.OffsetOf(type, "biPlanes").ToInt32());
        Assert.AreEqual(20, Marshal.OffsetOf(type, "biSizeImage").ToInt32());
        Assert.AreEqual(32, Marshal.OffsetOf(type, "biClrUsed").ToInt32());
    }

    [TestMethod]
    public void BitmapInfoHeader_FromByteArray_ReadsDibHeaderFields()
    {
        var type = NestedType("BitmapInfoHeader");
        byte[] buffer = new byte[40];
        BitConverter.GetBytes(40).CopyTo(buffer, 0);
        BitConverter.GetBytes(3).CopyTo(buffer, 4);
        BitConverter.GetBytes(2).CopyTo(buffer, 8);
        BitConverter.GetBytes((short)1).CopyTo(buffer, 12);
        BitConverter.GetBytes((short)24).CopyTo(buffer, 14);
        BitConverter.GetBytes(16).CopyTo(buffer, 20);

        var fromByteArray = typeof(ISynergy.Framework.UI.Converters.BinaryConverter).GetMethod("FromByteArray", AnyStatic)!.MakeGenericMethod(type);
        var header = fromByteArray.Invoke(null, [buffer])!;

        Assert.AreEqual(40, GetField<int>(header, "biSize"));
        Assert.AreEqual(3, GetField<int>(header, "biWidth"));
        Assert.AreEqual(2, GetField<int>(header, "biHeight"));
        Assert.AreEqual((short)1, GetField<short>(header, "biPlanes"));
        Assert.AreEqual((short)24, GetField<short>(header, "biBitCount"));
        Assert.AreEqual(16, GetField<int>(header, "biSizeImage"));
        Assert.AreEqual(0, GetField<int>(header, "biClrUsed"));
    }

    private static void SetField(object instance, string name, object value)
    {
        var field = instance.GetType().GetField(name, AnyInstance)
            ?? throw new InvalidOperationException($"Field {name} not found.");
        field.SetValue(instance, value);
    }

    private static T GetField<T>(object instance, string name)
    {
        var field = instance.GetType().GetField(name, AnyInstance)
            ?? throw new InvalidOperationException($"Field {name} not found.");
        return (T)field.GetValue(instance)!;
    }
}
