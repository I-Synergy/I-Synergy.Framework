using ISynergy.Framework.Mathematics.IO.NumPy;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ISynergy.Framework.Mathematics.IO.NumPy;

[TestClass]
[RequiresUnreferencedCode("These tests load NumPy arrays through runtime type information.")]
[RequiresDynamicCode("These tests load NumPy arrays, whose element type is only known at run time.")]
public class NpyFormatLimitTests
{
    private const long DefaultLimit = 268_435_456;

    [TestMethod]
    public void MaxNonSeekableStreamBytes_Default_IsQuarterGibibyte()
    {
        Assert.AreEqual(DefaultLimit, NpyFormat.MaxNonSeekableStreamBytes);
    }

    [TestMethod]
    public void MaxNonSeekableStreamBytes_ZeroOrNegative_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => NpyFormat.MaxNonSeekableStreamBytes = 0);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => NpyFormat.MaxNonSeekableStreamBytes = -1);
        Assert.AreEqual(DefaultLimit, NpyFormat.MaxNonSeekableStreamBytes);
    }

    [TestMethod]
    public void LoadMatrix_OversizedShapeOnNonSeekableStream_ThrowsWithoutLargeAllocation()
    {
        // A 6000 x 6000 float64 array needs 288,000,000 bytes, above the default cap. The body is absent.
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (6000, 6000), }", Array.Empty<byte>());
        using var stream = new ForwardOnlyStream(bytes);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(stream));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.IsLessThan(64L * 1024 * 1024, allocated, $"Loading allocated {allocated} bytes before failing.");
    }

    [TestMethod]
    public void LoadJagged_OversizedShapeOnNonSeekableStream_ThrowsInvalidDataException()
    {
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (65536, 65536), }", Array.Empty<byte>());
        using var stream = new ForwardOnlyStream(bytes);

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadJagged(stream));
    }

    [TestMethod]
    public void LoadMatrix_ShapeOverflowOnSeekableStream_ThrowsInvalidDataException()
    {
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (2147483647, 2147483647), }", new byte[8]);

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
    }

    [TestMethod]
    public void LoadMatrix_ShapeOverflowOnNonSeekableStream_ThrowsInvalidDataException()
    {
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (2147483647, 2147483647), }", Array.Empty<byte>());
        using var stream = new ForwardOnlyStream(bytes);

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(stream));
    }

    [TestMethod]
    public void LoadMatrix_DimensionTooLargeForInt_ThrowsInvalidDataException()
    {
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (99999999999), }", new byte[8]);

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
    }

    [TestMethod]
    [DataRow("{'fortran_order': False, 'shape': (2), }", DisplayName = "MissingDescr")]
    [DataRow("{'descr': '', 'fortran_order': False, 'shape': (2), }", DisplayName = "EmptyDescr")]
    [DataRow("{'descr': '<f', 'fortran_order': False, 'shape': (2), }", DisplayName = "DescrWithoutSize")]
    [DataRow("{'descr': '<fx', 'fortran_order': False, 'shape': (2), }", DisplayName = "DescrSizeNotNumeric")]
    [DataRow("{'descr': '<f8', 'shape': (2), }", DisplayName = "MissingFortranOrder")]
    [DataRow("{'descr': '<f8', 'fortran_order': maybe, 'shape': (2), }", DisplayName = "InvalidFortranOrder")]
    [DataRow("{'descr': '<f8', 'fortran_order': False, }", DisplayName = "MissingShape")]
    [DataRow("{'descr': '<f8', 'fortran_order': False, 'shape': (x), }", DisplayName = "NonNumericShape")]
    [DataRow("{'descr': '<f8', 'fortran_order': False, 'shape': (2, 3", DisplayName = "UnterminatedShape")]
    public void LoadMatrix_MalformedHeader_ThrowsInvalidDataException(string header)
    {
        var bytes = Npy(header, new byte[16]);

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
    }

    [TestMethod]
    public void LoadMatrix_BadMagic_ThrowsInvalidDataException()
    {
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (2), }", new byte[16]);
        bytes[0] = 0x00;

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
    }

    [TestMethod]
    public void LoadMatrix_PrefixTruncated_ThrowsInvalidDataException()
    {
        var bytes = new byte[] { 0x93, (byte)'N' };

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
    }

    [TestMethod]
    public void LoadMatrix_HeaderShorterThanDeclaredLength_ThrowsInvalidDataException()
    {
        var bytes = new byte[] { 0x93, (byte)'N', (byte)'U', (byte)'M', (byte)'P', (byte)'Y', 1, 0, 200, 0, (byte)'{' };

        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
    }

    [TestMethod]
    public void LoadMatrix_SmallArrayRoundTrip_ReturnsSameValues()
    {
        double[] source = [1.5, 2.5, 3.5, 4.5];
        var bytes = NpyFormat.Save(source);

        var loaded = (double[])NpyFormat.LoadMatrix(bytes);

        Assert.AreSequenceEqual(source, loaded);
    }

    [TestMethod]
    public void LoadMatrix_SmallTwoDimensionalRoundTrip_ReturnsSameValues()
    {
        var source = new double[,] { { 1.0, 2.0 }, { 3.0, 4.0 } };
        var bytes = NpyFormat.Save(source);

        var loaded = (double[,])NpyFormat.LoadMatrix(bytes);

        Assert.AreEqual(4.0, loaded[1, 1]);
        Assert.AreEqual(2.0, loaded[0, 1]);
    }

    [TestMethod]
    public void LoadMatrix_SmallArrayOnNonSeekableStream_ReturnsSameValues()
    {
        double[] source = [1.5, 2.5];
        var bytes = NpyFormat.Save(source);
        using var stream = new ForwardOnlyStream(bytes);

        var loaded = (double[])NpyFormat.LoadMatrix(stream);

        Assert.AreSequenceEqual(source, loaded);
    }

    [TestMethod]
    public void LoadMatrix_NonSeekableStreamAboveCap_ThrowsUntilCapIsRaised()
    {
        double[] source = [1.5, 2.5, 3.5, 4.5];
        var bytes = NpyFormat.Save(source);
        try
        {
            NpyFormat.MaxNonSeekableStreamBytes = 16;
            using (var refused = new ForwardOnlyStream(bytes))
                Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(refused));

            NpyFormat.MaxNonSeekableStreamBytes = 1024;
            using var accepted = new ForwardOnlyStream(bytes);
            var loaded = (double[])NpyFormat.LoadMatrix(accepted);

            Assert.AreSequenceEqual(source, loaded);
        }
        finally
        {
            NpyFormat.MaxNonSeekableStreamBytes = DefaultLimit;
        }

        Assert.AreEqual(DefaultLimit, NpyFormat.MaxNonSeekableStreamBytes);
    }

    [TestMethod]
    public void NpzDictionary_SmallArchiveRoundTrip_LoadsEntry()
    {
        double[] source = [1.5, 2.5, 3.5, 4.5];
        var bytes = NpzFormat.Save(new Dictionary<string, Array> { { "values.npy", source } });

        using var dictionary = NpzFormat.LoadMatrix(bytes);

        Assert.AreSequenceEqual(source, (double[])dictionary["values.npy"]);
    }

    [TestMethod]
    public void NpzDictionary_EntryAboveCap_ThrowsInvalidDataExceptionBeforeOpening()
    {
        double[] source = [1.5, 2.5, 3.5, 4.5];
        var bytes = NpzFormat.Save(new Dictionary<string, Array> { { "values.npy", source } });

        try
        {
            NpyFormat.MaxNonSeekableStreamBytes = 16;
            using var dictionary = NpzFormat.LoadMatrix(bytes);

            Assert.ThrowsExactly<InvalidDataException>(() => _ = dictionary["values.npy"]);
        }
        finally
        {
            NpyFormat.MaxNonSeekableStreamBytes = DefaultLimit;
        }
    }

    [TestMethod]
    public void NpzDictionary_DeflatedEntryWithOversizedHeader_ThrowsInvalidDataException()
    {
        // The entry is deflated, so its stream cannot seek; the header declares a 6000 x 6000 float64 array.
        var header = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (6000, 6000), }", Array.Empty<byte>());
        var archive = ZipWithEntry("values.npy", header);

        using var dictionary = NpzFormat.LoadMatrix(archive);

        Assert.ThrowsExactly<InvalidDataException>(() => _ = dictionary["values.npy"]);
    }

    [TestMethod]
    [DataRow("{'descr': '|S0', 'fortran_order': False, 'shape': (6000, 6000), }", DisplayName = "ZeroWidthString")]
    public void LoadMatrix_ZeroElementSize_ThrowsWithoutLargeAllocation(string header)
    {
        var bytes = Npy(header, new byte[16]);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(bytes));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.IsLessThan(16L * 1024 * 1024, allocated, $"Loading allocated {allocated} bytes before failing.");
    }

    [TestMethod]
    [DataRow("(10000000, 0)", DisplayName = "LargeOuterDimension")]
    [DataRow("(100000, 100000, 0)", DisplayName = "LargeOuterProduct")]
    public void LoadJagged_EmptyShapeWithLargeOuterDimensions_ThrowsWithoutLargeAllocation(string shape)
    {
        var bytes = Npy($"{{'descr': '<f8', 'fortran_order': False, 'shape': {shape}, }}", Array.Empty<byte>());

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadJagged(bytes));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.IsLessThan(16L * 1024 * 1024, allocated, $"Loading allocated {allocated} bytes before failing.");
    }

    [TestMethod]
    public void LoadMatrix_SmallEmptyShape_ReturnsEmptyArray()
    {
        var bytes = Npy("{'descr': '<f8', 'fortran_order': False, 'shape': (3, 0), }", Array.Empty<byte>());

        var loaded = (double[,])NpyFormat.LoadMatrix(bytes);

        Assert.AreEqual(3, loaded.GetLength(0));
        Assert.AreEqual(0, loaded.GetLength(1));
    }

    private static byte[] ZipWithEntry(string name, byte[] content)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using var entryStream = entry.Open();
            entryStream.Write(content);
        }

        return stream.ToArray();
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

    /// <summary>
    ///     A read-only stream over a byte array that reports <see cref="Stream.CanSeek"/> as false, as a zip entry does.
    /// </summary>
    private sealed class ForwardOnlyStream : Stream
    {
        private readonly MemoryStream inner;

        public ForwardOnlyStream(byte[] bytes)
        {
            inner = new MemoryStream(bytes);
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                inner.Dispose();

            base.Dispose(disposing);
        }
    }
}
