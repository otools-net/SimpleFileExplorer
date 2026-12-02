using System.Security.Cryptography;
using Otools.Net.Sfe.Core.Files.Compression.Reading;

namespace Otools.Net.Sfe.Core.Files.Compression.Writing;

/// <summary>The streams an entry's data goes through: the zip kept open, AES-256 in CTR mode.</summary>
public sealed partial class ZipWriter
{
    /// <summary>The zip under an entry's streams: the entry ends, the zip stays open.</summary>
    private sealed class KeptOpen(Stream inner) : Stream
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

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);

        public override void Write(ReadOnlySpan<byte> buffer) => inner.Write(buffer);

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => inner.WriteAsync(buffer, cancellationToken);
    }

    /// <summary>
    /// WinZip AES while writing: AES-CTR (a little-endian counter from 1), HMAC-SHA1 of what it writes.
    /// </summary>
    private sealed class AesCtrWriter : Stream
    {
        private readonly Stream _inner;
        private readonly Aes _aes;
        private readonly IncrementalHash _mac;
        private readonly byte[] _counter = new byte[16];
        private readonly byte[] _keystream = new byte[16];
        private byte[] _work = new byte[64 * 1024];
        private int _used = 16;

        public AesCtrWriter(Stream inner, byte[] key, byte[] macKey)
        {
            _inner = inner;
            _aes = System.Security.Cryptography.Aes.Create();
            _aes.Key = key;
            _mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA1, macKey);
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>The first 10 bytes of the HMAC of all that was written: what follows the data.</summary>
        public byte[] AuthenticationCode() => _mac.GetHashAndReset()[..ZipEncryption.AesAuthCode];

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (_work.Length < buffer.Length)
                _work = new byte[buffer.Length];
            var data = _work.AsSpan(0, buffer.Length);
            for (var i = 0; i < buffer.Length; i++)
            {
                if (_used == 16)
                    Next();
                data[i] = (byte)(buffer[i] ^ _keystream[_used++]);
            }
            _mac.AppendData(data);
            _inner.Write(data);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        private void Next()
        {
            for (var i = 0; i < 16 && ++_counter[i] == 0; i++) { }
            _aes.EncryptEcb(_counter, _keystream, PaddingMode.None);
            _used = 0;
        }

        public override void Flush() => _inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _aes.Dispose();
                _mac.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
