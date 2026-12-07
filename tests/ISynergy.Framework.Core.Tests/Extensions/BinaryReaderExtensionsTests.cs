using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class BinaryReaderExtensionsTests
{
    private static readonly int[] FirstRow = [1, 2, 3];
    private static readonly int[] SecondRow = [4, 5, 6];

    [StructLayout(LayoutKind.Sequential)]
    private struct Pair
    {
        public int First;
        public int Second;
    }

    private static BinaryReader ReaderOf(params int[] values)
    {
        var stream = new MemoryStream();

        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            foreach (var value in values)
                writer.Write(value);
        }

        stream.Position = 0;
        return new BinaryReader(stream);
    }

    [TestMethod]
    public void Read_StreamWithStruct_ReturnsTrueAndFillsStructure()
    {
        using var reader = ReaderOf(7, 9);

        var result = reader.Read<Pair>(out var pair);

        Assert.IsTrue(result);
        Assert.AreEqual(7, pair.First);
        Assert.AreEqual(9, pair.Second);
    }

    [TestMethod]
    public void Read_EmptyStream_ReturnsFalseAndDefaultStructure()
    {
        using var reader = ReaderOf();

        var result = reader.Read<Pair>(out var pair);

        Assert.IsFalse(result);
        Assert.AreEqual(default(Pair), pair);
    }

    [TestMethod]
    public void Read_ConsecutiveCalls_ReadSuccessiveStructures()
    {
        using var reader = ReaderOf(1, 2, 3, 4);

        reader.Read<Pair>(out var first);
        reader.Read<Pair>(out var second);

        Assert.AreEqual(1, first.First);
        Assert.AreEqual(4, second.Second);
        Assert.IsFalse(reader.Read<Pair>(out _));
    }

    [TestMethod]
    public void ReadJagged_RowsAndColumns_ReturnsRowsInOrder()
    {
        using var reader = ReaderOf(1, 2, 3, 4, 5, 6);

        var matrix = reader.ReadJagged<int>(2, 3);

        Assert.HasCount(2, matrix);
        Assert.AreSequenceEqual(FirstRow, matrix[0]);
        Assert.AreSequenceEqual(SecondRow, matrix[1]);
    }

    [TestMethod]
    public void ReadMatrix_RowsAndColumns_ReturnsRowMajorMatrix()
    {
        using var reader = ReaderOf(1, 2, 3, 4, 5, 6);

        var matrix = reader.ReadMatrix<int>(2, 3);

        Assert.AreEqual(2, matrix.GetLength(0));
        Assert.AreEqual(3, matrix.GetLength(1));
        Assert.AreEqual(1, matrix[0, 0]);
        Assert.AreEqual(3, matrix[0, 2]);
        Assert.AreEqual(4, matrix[1, 0]);
        Assert.AreEqual(6, matrix[1, 2]);
    }

    [TestMethod]
    [RequiresUnreferencedCode("ReadMatrix(Type, ...) builds an array type from a runtime type.")]
    [RequiresDynamicCode("ReadMatrix(Type, ...) builds an array type from a runtime type.")]
    public void ReadMatrix_ByRuntimeType_ReturnsArrayWithRequestedLengths()
    {
        using var reader = ReaderOf(1, 2, 3, 4, 5, 6);

        var matrix = reader.ReadMatrix(typeof(int), 2, 3);

        Assert.AreEqual(typeof(int[,]), matrix.GetType());
        Assert.AreEqual(2, matrix.GetLength(0));
        Assert.AreEqual(3, matrix.GetLength(1));
        Assert.AreEqual(5, matrix.GetValue(1, 1));
    }
}
