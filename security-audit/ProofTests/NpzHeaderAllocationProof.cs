using ISynergy.Framework.Mathematics.IO.NumPy;
using System.IO.Compression;
using System.Text;

namespace SecurityAudit;

/// <summary>
/// Finding 7. NpyFormat.ValidateShape bounds the declared shape by the bytes left in the stream
/// only when the stream can seek. A zip entry stream cannot seek, so a tiny header can make the
/// reader allocate the whole declared array before any data is read.
/// The shape used here is 6000 x 6000 float64 (about 288 MB) so the proof is safe to run;
/// the same header with 46000 x 46000 would ask for about 17 GB.
/// Each test asserts the SECURE behaviour, so it fails while the flaw exists.
/// </summary>
[TestClass]
public class NpzHeaderAllocationProof
{
    private const long AllocationBudgetBytes = 64L * 1024 * 1024;

    private static byte[] NpyHeaderOnly(string shape)
    {
        var header = $"{{'descr': '<f8', 'fortran_order': False, 'shape': ({shape}), }}";
        // Pad so the header ends with a newline, as NumPy writes it.
        header = header.PadRight(63) + "\n";
        var headerBytes = Encoding.ASCII.GetBytes(header);

        using var ms = new MemoryStream();
        ms.WriteByte(0x93);
        ms.Write("NUMPY"u8);
        ms.WriteByte(1);
        ms.WriteByte(0);
        ms.Write(BitConverter.GetBytes((ushort)headerBytes.Length));
        ms.Write(headerBytes);
        return ms.ToArray();
    }

    private static byte[] ZipWithEntry(byte[] payload)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("a.npy", CompressionLevel.Optimal);
            using var s = entry.Open();
            s.Write(payload);
        }
        return ms.ToArray();
    }

    [TestMethod]
    public void Control_SeekableStream_RejectsOversizedShapeBeforeAllocating()
    {
        var bytes = NpyHeaderOnly("6000, 6000");
        var before = GC.GetAllocatedBytesForCurrentThread();

        using var stream = new MemoryStream(bytes);
        Assert.IsTrue(stream.CanSeek);
        Assert.ThrowsExactly<InvalidDataException>(() => NpyFormat.LoadMatrix(stream));

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.IsLessThan(AllocationBudgetBytes, allocated, $"control allocated {allocated:N0} bytes");
    }

    [TestMethod]
    public void ZipEntryStream_MustNotAllocateTheDeclaredShapeBeforeReadingData()
    {
        var zipBytes = ZipWithEntry(NpyHeaderOnly("6000, 6000"));
        Console.WriteLine($"zip size: {zipBytes.Length} bytes for a header declaring ~288 MB");

        using var archive = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
        using var entryStream = archive.GetEntry("a.npy")!.Open();
        Assert.IsFalse(entryStream.CanSeek, "precondition: zip entry streams cannot seek");

        var before = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            NpyFormat.LoadMatrix(entryStream);
        }
        catch (InvalidDataException)
        {
            // Expected both before and after a fix: the data really is short.
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"allocated before failing: {allocated:N0} bytes");
        Assert.IsLessThan(AllocationBudgetBytes, allocated,
            $"Reader allocated {allocated:N0} bytes from a {zipBytes.Length}-byte file (unvalidated header shape).");
    }
}
