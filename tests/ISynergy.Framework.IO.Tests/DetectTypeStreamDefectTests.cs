using ISynergy.Framework.IO.Analyzers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.IO.Tests;

[TestClass]
public class DetectTypeStreamDefectTests
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];

    [TestMethod]
    public void DetectType_NonSeekableStream_DetectsContent()
    {
        var analyzer = new FileTypeAnalyzer();
        using var stream = new NonSeekableStream(PngSignature);

        var result = analyzer.DetectType(stream, "png");

        Assert.IsNotNull(result);
        Assert.AreEqual("Portable Network Graphic", result.Name);
    }

    [TestMethod]
    public void DetectType_StreamReturningShortReads_DetectsFullContent()
    {
        var analyzer = new FileTypeAnalyzer();
        using var stream = new OneByteReadStream(PngSignature);

        var result = analyzer.DetectType(stream, "png");

        Assert.IsNotNull(result);
        Assert.AreEqual("Portable Network Graphic", result.Name);
    }

    [TestMethod]
    public void GetMimeTypeByExtension_EmptyExtension_ReturnsNull()
    {
        var analyzer = new FileTypeAnalyzer();

        Assert.IsNull(analyzer.GetMimeTypeByExtension(string.Empty));
    }

    [TestMethod]
    public void GetMimeTypeByExtension_PartialAlias_ReturnsNull()
    {
        var analyzer = new FileTypeAnalyzer();

        Assert.IsNull(analyzer.GetMimeTypeByExtension("jp"));
    }

    [TestMethod]
    public void DetectType_PartialAlias_DoesNotMatchType()
    {
        var analyzer = new FileTypeAnalyzer();
        var jpegHeader = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46 };

        var result = analyzer.DetectType(jpegHeader, "jp");

        Assert.IsNull(result);
    }

    [TestMethod]
    public void DetectType_DefinitionWithEmptySignature_DoesNotMatchEveryFile()
    {
        const string definitions = "[{\"offset\":0,\"signature\":\"\",\"additional\":\"\",\"name\":\"Empty Signature\",\"extension\":\"bin\",\"mimetype\":\"application/x-empty\",\"alias\":\"\"}]";
        var analyzer = new CustomFileTypeAnalyzer(definitions);

        var result = analyzer.DetectType(new byte[] { 1, 2, 3 }, "bin");

        Assert.AreNotEqual("Empty Signature", result?.Name);
    }

    /// <summary>Seekable only through the Stream base; CanSeek is false so callers must read sequentially.</summary>
    private sealed class NonSeekableStream(byte[] data) : Stream
    {
        private readonly MemoryStream _inner = new(data);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>A seekable stream that returns at most one byte per Read call.</summary>
    private sealed class OneByteReadStream(byte[] data) : MemoryStream(data)
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            base.Read(buffer, offset, Math.Min(count, 1));
    }
}
