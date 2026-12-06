namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// A read-only view of a stream that stops a metadata reader going too far: after <c>maxBytes</c> read, or once
/// <c>deadline</c> has passed, every read throws <see cref="PhotoReadLimitException"/>. Seeking costs nothing and is
/// allowed: readers skip a video's frames that way.
/// </summary>
/// <param name="inner">The file, left open (the caller disposes of it).</param>
/// <param name="maxBytes">Bytes that may be read in all.</param>
/// <param name="deadline">When reads stop being served (<see cref="Environment.TickCount64"/>, milliseconds).</param>
internal sealed class BoundedReadStream(Stream inner, long maxBytes, long deadline) : Stream
{
    private long _read;

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => inner.CanSeek;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => inner.Length;

    /// <inheritdoc/>
    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer)
    {
        if (_read >= maxBytes)
            throw new PhotoReadLimitException($"More than {maxBytes:N0} bytes read");
        if (Environment.TickCount64 >= deadline)
            throw new PhotoReadLimitException("Reading took too long");
        var read = inner.Read(buffer[..(int)Math.Min(buffer.Length, maxBytes - _read)]);
        _read += read;
        return read;
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    /// <inheritdoc/>
    public override void Flush() { }

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
