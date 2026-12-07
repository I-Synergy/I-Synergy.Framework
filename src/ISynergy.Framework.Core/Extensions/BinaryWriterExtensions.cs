using System.Runtime.InteropServices;


namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Binary writer extensions.
/// </summary>
public static class BinaryWriterExtensions
{
    /// <summary>
    ///   Reads a <c>struct</c> from a stream.
    /// </summary>
    ///
    public static bool Write<T>(this BinaryWriter stream, T[] array)
        where T : struct
    {
        int size = Marshal.SizeOf<T>();
        byte[] buffer = new byte[size * array.Length];

        Buffer.BlockCopy(array, 0, buffer, 0, buffer.Length);
        stream.Write(buffer, 0, buffer.Length);

        return true;
    }
}
