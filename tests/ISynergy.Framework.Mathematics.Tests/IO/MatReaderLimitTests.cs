using ISynergy.Framework.Mathematics.IO.Mat;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;

namespace ISynergy.Framework.Mathematics.IO;

[TestClass]
[RequiresDynamicCode("These tests load MAT arrays, whose element type is only known at run time.")]
public class MatReaderLimitTests
{
    private const int Matrix = 14;
    private const int Compressed = 15;

    [TestMethod]
    public void Value_DimensionsLargerThanData_ThrowsWithoutLargeAllocation()
    {
        var file = MatFile(NumericMatrix([6000, 6000], declaredBytes: 8));

        var before = GC.GetAllocatedBytesForCurrentThread();
        using var reader = new MatReader(file);
        Assert.ThrowsExactly<InvalidDataException>(() => _ = reader["a"].Value);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.IsLessThan(16L * 1024 * 1024, allocated, $"Loading allocated {allocated} bytes before failing.");
    }

    [TestMethod]
    public void Constructor_DataLengthLargerThanFile_ThrowsInvalidDataException()
    {
        var file = MatFile(NumericMatrix([1, 1], declaredBytes: int.MaxValue / 2));

        Assert.ThrowsExactly<InvalidDataException>(() => new MatReader(file, lazy: false));
    }

    [TestMethod]
    public void Constructor_NegativeDimension_ThrowsInvalidDataException()
    {
        var file = MatFile(NumericMatrix([-1, 1], declaredBytes: 8));

        Assert.ThrowsExactly<InvalidDataException>(() => new MatReader(file));
    }

    [TestMethod]
    public void Constructor_NestingBeyondLimit_ThrowsInvalidDataException()
    {
        var file = MatFile(CompressedElement(NestedCells(5000)));

        Assert.ThrowsExactly<InvalidDataException>(() => new MatReader(file));
    }

    [TestMethod]
    public void Value_ModestNesting_IsRead()
    {
        var file = MatFile(CompressedElement(NestedCells(10)));

        using var reader = new MatReader(file);

        Assert.AreEqual(1, reader["a"].Count);
    }

    [TestMethod]
    public void Value_CompressedDataAboveLimit_ThrowsUntilLimitIsRaised()
    {
        var original = MatReader.MaxDecompressedBytes;
        var file = MatFile(CompressedElement(NumericMatrix([1, 1000], declaredBytes: 8000, data: new byte[8000])));
        try
        {
            MatReader.MaxDecompressedBytes = 1024;
            using (var refused = new MatReader(file))
                Assert.ThrowsExactly<InvalidDataException>(() => _ = refused["a"].Value);

            MatReader.MaxDecompressedBytes = 1024 * 1024;
            using var accepted = new MatReader(file, autoTranspose: false);

            Assert.HasCount(1000, (double[,])accepted["a"].Value);
        }
        finally
        {
            MatReader.MaxDecompressedBytes = original;
        }
    }

    [TestMethod]
    public void MaxDecompressedBytes_ZeroOrNegative_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MatReader.MaxDecompressedBytes = 0);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MatReader.MaxDecompressedBytes = -1);
    }

    private static byte[] MatFile(byte[] element)
    {
        var header = new byte[128];
        Array.Fill(header, (byte)' ', 0, 116);
        header[125] = 1;
        header[126] = (byte)'I';
        header[127] = (byte)'M';
        return [.. header, .. element];
    }

    // Writes the matrix tag, flags, dimensions and the one-character name "a".
    private static void WritePreamble(BinaryWriter writer, int length, byte arrayClass, int[] dimensions)
    {
        writer.Write(Matrix);
        writer.Write(length);
        writer.Write(6);
        writer.Write(8);
        writer.Write(new byte[] { arrayClass, 0, 0, 0, 0, 0, 0, 0 });
        writer.Write(5);
        writer.Write(dimensions.Length * 4);
        foreach (var dimension in dimensions)
            writer.Write(dimension);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(new byte[] { (byte)'a', 0, 0, 0 });
    }

    private static byte[] NumericMatrix(int[] dimensions, int declaredBytes, byte[] data = null)
    {
        data ??= new byte[8];
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        WritePreamble(writer, 48 + data.Length, 6, dimensions);
        writer.Write(9);
        writer.Write(declaredBytes);
        writer.Write(data);
        writer.Flush();
        return stream.ToArray();
    }

    private static byte[] NestedCells(int depth)
    {
        var element = NumericMatrix([1, 1], declaredBytes: 8);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        for (var level = 0; level < depth; level++)
            WritePreamble(writer, (depth - level - 1) * 48 + element.Length + 40, 1, [1, 1]);
        writer.Write(element);
        writer.Flush();
        return stream.ToArray();
    }

    private static byte[] CompressedElement(byte[] content)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true))
            zlib.Write(content);

        return [.. BitConverter.GetBytes(Compressed), .. BitConverter.GetBytes((int)compressed.Length), .. compressed.ToArray()];
    }
}
