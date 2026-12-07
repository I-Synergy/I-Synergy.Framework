using ISynergy.Framework.UI.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace ISynergy.Framework.UI.WPF.Services;

/// <summary>
/// Covers the conversion of a device independent bitmap into a bitmap frame. The clipboard is never read,
/// so these tests need no window and no STA thread.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
[RequiresUnreferencedCode("Calls the private bitmap conversion of ClipboardService through reflection.")]
[RequiresDynamicCode("Calls the private bitmap conversion of ClipboardService through reflection.")]
public class ClipboardServiceTests
{
    [TestMethod]
    public void CreateBitmapFrame_DeviceIndependentBitmap_ReturnsFrameWithBitmapDimensions()
    {
        var dib = CreateDib(width: 2, height: 3);

        var frame = InvokeCreateBitmapFrame(dib);

        Assert.AreEqual(2, frame.PixelWidth);
        Assert.AreEqual(3, frame.PixelHeight);
    }

    private static BitmapFrame InvokeCreateBitmapFrame(byte[] dib)
    {
        var method = typeof(ClipboardService).GetMethod("CreateBitmapFrame", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("CreateBitmapFrame not found.");
        return (BitmapFrame)method.Invoke(null, [dib])!;
    }

    private static byte[] CreateDib(int width, int height)
    {
        const int bitsPerPixel = 24;
        var rowBytes = ((width * bitsPerPixel + 31) / 32) * 4;
        var imageSize = rowBytes * height;

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(40);                   // biSize
            writer.Write(width);                // biWidth
            writer.Write(height);               // biHeight
            writer.Write((short)1);             // biPlanes
            writer.Write((short)bitsPerPixel);  // biBitCount
            writer.Write(0);                    // biCompression (BI_RGB)
            writer.Write(imageSize);            // biSizeImage
            writer.Write(0);                    // biXPelsPerMeter
            writer.Write(0);                    // biYPelsPerMeter
            writer.Write(0);                    // biClrUsed
            writer.Write(0);                    // biClrImportant
            writer.Write(new byte[imageSize]);  // pixel data
        }

        return stream.ToArray();
    }
}
