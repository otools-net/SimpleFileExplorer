using System.Net;

namespace Otools.Net.Sfe.Core.Connections.Outbound;

/// <summary>
/// A request's body sent through <see cref="OutboundGuard"/>: each write of it calls <paramref name="progress"/>, so
/// the guard's limit (<see cref="OutboundPolicy.AnswerTimeout"/>) counts from the last bytes sent, not from the
/// start. A file sent whole (WebDAV's <c>PUT</c>) takes as long as it takes while it moves; a provider silent once it
/// has the body is still given up on.
/// </summary>
internal sealed class OutboundBody : HttpContent
{
    private readonly HttpContent _inner;
    private readonly Action _progress;

    public OutboundBody(HttpContent inner, Action progress)
    {
        _inner = inner;
        _progress = progress;
        foreach (var (name, values) in inner.Headers)
            Headers.TryAddWithoutValidation(name, values);
    }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override Task SerializeToStreamAsync(
        Stream stream,
        TransportContext? context,
        CancellationToken cancellationToken
    ) => _inner.CopyToAsync(new Progress(stream, _progress), context, cancellationToken);

    protected override bool TryComputeLength(out long length)
    {
        length = _inner.Headers.ContentLength ?? -1;
        return length >= 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _inner.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>The connection's stream, telling each write; left open (the handler owns it).</summary>
    private sealed class Progress(Stream inner, Action progress) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            inner.Write(buffer, offset, count);
            progress();
        }

        public override async ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            await inner.WriteAsync(buffer, cancellationToken);
            progress();
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush() => inner.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
