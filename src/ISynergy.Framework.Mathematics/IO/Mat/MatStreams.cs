namespace ISynergy.Framework.Mathematics.IO.Mat;

/// <summary>
///   Read-only view over a decompression stream that stops once the shared decompression budget of a
///   <see cref="MatReader"/> is used up.
/// </summary>
internal sealed class MatDecompressionStream : Stream
{
    private readonly Stream _inner;
    private readonly MatReader _owner;

    public MatDecompressionStream(Stream inner, MatReader owner)
    {
        _inner = inner;
        _owner = owner;
    }

    /// <summary>
    ///   Gets the number of decompressed bytes that may still be read.
    /// </summary>
    public long Remaining => _owner.RemainingDecompressedBytes;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var read = _inner.Read(buffer);

        if (read > _owner.RemainingDecompressedBytes)
            throw new InvalidDataException(
                "The compressed MAT data exceeds the decompression limit. Raise MatReader.MaxDecompressedBytes to load it.");

        _owner.RemainingDecompressedBytes -= read;
        return read;
    }

    public override void Flush()
    {
        // Nothing is buffered for writing.
    }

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
