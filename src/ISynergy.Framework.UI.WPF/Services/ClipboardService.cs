using ISynergy.Framework.Core.Models.Results;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Converters;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Service for handling clipboard actions.
/// </summary>
public class ClipboardService : IClipboardService
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct BitmapFileHeader
    {
        public static readonly short BM = 0x4d42;

        // BM
        public short bfType;
        public int bfSize;
        public short bfReserved1;
        public short bfReserved2;
        public int bfOffBits;
    }

    /// <summary>
    /// Reads a device-independent bitmap from the clipboard.
    /// </summary>
    /// <remarks>
    /// Implementation detail: it returns a WPF <c>BitmapSource</c>, a platform type that does not belong
    /// on the shared surface. The public contract is <see cref="GetImageFromClipboardAsync"/>.
    /// </remarks>
    /// <returns>The bitmap source, or <see langword="null"/> when the clipboard holds no bitmap.</returns>
    private static Task<object?> GetBitmapSourceFromClipboardAsync()
    {
        if ((Clipboard.GetData("DeviceIndependentBitmap") is MemoryStream memoryStream))
        {
            var buffer = new byte[Convert.ToInt32(memoryStream.Length - 1) + 1];
            _ = memoryStream.Read(buffer, 0, buffer.Length);

            return Task.FromResult<object?>(CreateBitmapFrame(buffer));
        }

        return Task.FromResult<object?>(null);
    }

    /// <summary>
    /// Converts the bytes of a device independent bitmap (without the file header) to a bitmap frame.
    /// </summary>
    /// <param name="buffer">The DIB bytes: a BITMAPINFOHEADER followed by the pixel data.</param>
    /// <returns>A frame of the bitmap.</returns>
    private static BitmapFrame CreateBitmapFrame(byte[] buffer)
    {
        BitmapInfoHeader iInfoHeader = BinaryConverter.FromByteArray<BitmapInfoHeader>(buffer);

        var fileHeaderSize = Marshal.SizeOf<BitmapFileHeader>();
        var infoHeaderSize = iInfoHeader.biSize;
        var fileSize = fileHeaderSize + iInfoHeader.biSize + iInfoHeader.biSizeImage;

        var header = new BitmapFileHeader
        {
            bfType = BitmapFileHeader.BM,
            bfSize = fileSize,
            bfReserved1 = 0,
            bfReserved2 = 0,
            bfOffBits = fileHeaderSize + infoHeaderSize + iInfoHeader.biClrUsed * 4
        };

        var bytes = BinaryConverter.ToByteArray<BitmapFileHeader>(header);

        var stream = new MemoryStream();
        stream.Write(bytes, 0, fileHeaderSize);
        stream.Write(buffer, 0, buffer.Length);
        stream.Seek(0, SeekOrigin.Begin);

        return BitmapFrame.Create(stream);
    }

    public async Task<ImageResult?> GetImageFromClipboardAsync()
    {
        if (await ClipboardService.GetBitmapSourceFromClipboardAsync() is ImageSource imageSource)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create((BitmapSource)imageSource));

            using (var stream = new MemoryStream())
            {
                encoder.Save(stream);
                return new ImageResult(stream.ToArray(), "image/png");
            }
        }

        return null;
    }
}
