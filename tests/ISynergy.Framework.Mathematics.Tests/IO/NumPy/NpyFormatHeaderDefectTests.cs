using ISynergy.Framework.Mathematics.IO.NumPy;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace ISynergy.Framework.Mathematics.IO.NumPy;

[TestClass]
[RequiresDynamicCode("These tests load NumPy arrays, whose element type is only known at run time.")]
public class NpyFormatHeaderDefectTests
{
    private static readonly double[] ExpectedValues = [1.5, 2.5];

    [TestMethod]
    public void LoadMatrix_BodyShorterThanShape_ThrowsInvalidDataException()
    {
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (4), }", new byte[8]);

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
    }

    [TestMethod]
    public void LoadMatrix_NegativeDimension_ThrowsInvalidDataException()
    {
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (-1), }", Array.Empty<byte>());

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
    }

    [TestMethod]
    public void LoadMatrix_ValidDocument_ReturnsValues()
    {
        var body = new byte[16];
        BitConverter.GetBytes(1.5).CopyTo(body, 0);
        BitConverter.GetBytes(2.5).CopyTo(body, 8);
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (2), }", body);

        var values = (double[])NpyFormat.LoadMatrix(bytes);

        Assert.AreSequenceEqual(ExpectedValues, values);
    }

    [TestMethod]
    public void LoadMatrix_OneDimensionalShapeWithTrailingComma_ReturnsValues()
    {
        // NumPy writes one-dimensional shapes as "(2,)".
        var body = new byte[16];
        BitConverter.GetBytes(1.5).CopyTo(body, 0);
        BitConverter.GetBytes(2.5).CopyTo(body, 8);
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (2,), }", body);

        var values = (double[])NpyFormat.LoadMatrix(bytes);

        Assert.AreSequenceEqual(ExpectedValues, values);
    }

    [TestMethod]
    public void LoadMatrix_ZeroLengthDimension_ReturnsEmptyArrayWithoutData()
    {
        // An empty array needs no data, even though the shape would need bytes if it held elements.
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (3, 0), }", Array.Empty<byte>());

        var values = NpyFormat.LoadMatrix(bytes);

        Assert.IsEmpty(values);
    }

    private static byte[] Npy(string header, byte[] body)
    {
        var headerBytes = Encoding.ASCII.GetBytes(header);
        using var stream = new MemoryStream();
        stream.Write(new byte[] { 0x93, (byte)'N', (byte)'U', (byte)'M', (byte)'P', (byte)'Y', 1, 0 });
        stream.Write(BitConverter.GetBytes((ushort)headerBytes.Length));
        stream.Write(headerBytes);
        stream.Write(body);
        return stream.ToArray();
    }
}
