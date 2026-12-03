using Otools.Net.Sfe.Core.Files.Compression.Streams;

namespace Otools.Net.Sfe.Core.Files.Compression.Reading;

/// <summary>The streams the reader hands out: bounded, kept open, errors wrapped, owners.</summary>
public static partial class ArchiveReader
{
    /// <summary>
    /// A decompressed stream read through, keeping its length and last 1 KB (where a tar's end mark is).
    /// </summary>
    private sealed class TailStream(Stream inner) : Stream
    {
        private readonly byte[] _last = new byte[1024];
        private long _length;

        public bool EndsWithTarMark =>
            _length >= _last.Length && _length % 512 == 0 && !_last.AsSpan().ContainsAnyExcept((byte)0);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => _length;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var read = inner.Read(buffer);
            var data = buffer[..read];
            if (data.Length >= _last.Length)
            {
                data[^_last.Length..].CopyTo(_last);
            }
            else if (data.Length > 0)
            {
                _last.AsSpan(data.Length).CopyTo(_last);
                data.CopyTo(_last.AsSpan(_last.Length - data.Length));
            }
            _length += read;
            return read;
        }

        public override void Flush() { }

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

    /// <summary>
    /// The archive's file under one entry's stream: the entry ends, the file stays open for the next.
    /// </summary>
    private sealed class KeptOpen(Stream inner) : ReadOnlyStream(inner)
    {
        public override bool CanSeek => true;
        public override long Length => Inner.Length;
        public override long Position
        {
            get => Inner.Position;
            set => Inner.Position = value;
        }

        public override long Seek(long offset, SeekOrigin origin) => Inner.Seek(offset, origin);

        public override int Read(Span<byte> buffer) => Inner.Read(buffer);

        protected override void Dispose(bool disposing) { }
    }

    /// <summary>
    /// SharpCompress' errors while an entry's data is read (a wrong password, a damaged block), as
    /// <see cref="ArchiveException"/>.
    /// </summary>
    private sealed class WrappedErrors(Stream inner) : ReadOnlyStream(inner)
    {
        public override int Read(Span<byte> buffer)
        {
            try
            {
                return Inner.Read(buffer);
            }
            catch (Exception error)
                when (error is not (ArchiveException or OperationCanceledException or OutOfMemoryException))
            {
                return Wrap<int>(() => throw error);
            }
        }

        // SharpCompress reads the rest of an entry when its stream is closed: its errors come then too.
        protected override void Dispose(bool disposing) =>
            Wrap(() =>
            {
                base.Dispose(disposing);
                return 0;
            });
    }

    /// <summary>What an entry's stream keeps open: the reader (or archive), then the file.</summary>
    private sealed class Owner(IDisposable reader, Stream file) : IDisposable
    {
        public void Dispose()
        {
            reader.Dispose();
            file.Dispose();
        }
    }
}
