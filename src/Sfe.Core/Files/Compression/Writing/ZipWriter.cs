using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Otools.Net.Sfe.Core.Files.Compression.Reading;

namespace Otools.Net.Sfe.Core.Files.Compression.Writing;

/// <summary>
/// SFE's own zip writer (agents/docs/features/compression.md): neither .NET's <c>ZipArchive</c> nor SharpCompress
/// writes encrypted zips, nor takes any deflate level. Writes to a seekable stream: each entry's local header gets its
/// CRC and sizes written back after its data (no data descriptors), Zip64 for an entry near 4 GB and for the archive
/// past 65 535 entries or 4 GB, UTF-8 names, the modified time (DOS, and the extended timestamp in UTC), deflate at
/// levels 0–9 (0: stored), and with a password WinZip AES-256 (AE-2: no CRC, which would leak small files' content; a
/// new salt per entry). The central directory goes to a temporary file until the end: memory stays flat whatever the
/// count.
/// </summary>
public sealed partial class ZipWriter : IDisposable, IAsyncDisposable
{
    private const uint LocalSignature = 0x04034b50;
    private const uint CentralSignature = 0x02014b50;
    private const uint EndSignature = 0x06054b50;
    private const uint End64Signature = 0x06064b50;
    private const uint Locator64Signature = 0x07064b50;
    private const ushort Utf8Flag = 0x0800;
    private const ushort EncryptedFlag = 0x0001;
    private const ushort AesMethod = 99;
    private const int AesStrength = 3;
    private const int BufferSize = 1 << 20;

    /// <summary>An entry this close to 4 GB gets Zip64 sizes (deflate and encryption may add a little).</summary>
    private const long Zip64Threshold = uint.MaxValue - (64L << 20);

    private readonly Stream _output;
    private readonly byte[]? _password;
    private readonly FileStream _directory;
    private readonly byte[] _buffer = new byte[BufferSize];
    private long _entries;
    private bool _finished;

    /// <param name="output">Where the zip goes: seekable and writable, at its start.</param>
    /// <param name="password">Encrypts every file with AES-256 (the names stay readable); null: none.</param>
    public ZipWriter(Stream output, string? password = null)
    {
        if (!output.CanSeek || !output.CanWrite)
            throw new ArgumentException("A zip is written to a seekable stream.", nameof(output));
        _output = output;
        _password = string.IsNullOrEmpty(password) ? null : Encoding.UTF8.GetBytes(password);
        _directory = new FileStream(
            Path.Combine(Path.GetTempPath(), $"sfe-zip-{Guid.NewGuid():N}.dir"),
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            64 * 1024,
            FileOptions.DeleteOnClose
        );
    }

    /// <summary>Entries written so far.</summary>
    public long Entries => _entries;

    /// <summary>Bytes of the zip so far.</summary>
    public long Length => _output.Position;

    /// <summary>
    /// A folder entry (<paramref name="name"/> without its trailing <c>/</c>): what keeps an empty folder.
    /// </summary>
    public void AddFolder(string name, DateTime modified)
    {
        var header = new EntryHeader(
            Encoding.UTF8.GetBytes(name.TrimEnd('/') + "/"),
            Version: 20,
            Flags: Utf8Flag,
            Method: 0,
            DataMethod: 0,
            modified,
            Folder: true
        );
        var offset = _output.Position;
        WriteLocal(header, Extras(zip64: false, modified, aes: false, method: 0), zip64: false);
        AddCentral(header, new EntryData(Crc: 0, Packed: 0, Size: 0), offset);
    }

    /// <summary>
    /// A file entry: <paramref name="file"/>'s data read to its end, deflated at <paramref name="level"/> (0: stored),
    /// encrypted when the writer has a password. <paramref name="read"/> is told the bytes read, as they are.
    /// </summary>
    /// <returns>The bytes the entry's data takes in the zip.</returns>
    public async Task<long> AddFileAsync(
        ZipEntrySource file,
        int level,
        Action<int>? read = null,
        CancellationToken cancel = default
    )
    {
        var (name, modified, input) = file;
        if (level is < 0 or > 9)
            throw new ArgumentOutOfRangeException(nameof(level), "A level is 0 (stored) to 9.");
        var aes = _password is not null;
        // Known before writing: the local header has room for the Zip64 sizes only when they may be needed.
        var zip64 = !input.CanSeek || input.Length - input.Position >= Zip64Threshold;
        var header = FileHeader(name, modified, level, zip64);
        var offset = _output.Position;
        WriteLocal(header, Extras(zip64, modified, aes, header.DataMethod), zip64);
        var dataStart = _output.Position;

        var cipher = aes ? StartEncryption() : null;
        var (crc, size) = await WriteDataAsync(input, cipher, level, read, cancel).ConfigureAwait(false);
        if (cipher is not null)
        {
            _output.Write(cipher.AuthenticationCode());
            cipher.Dispose();
        }
        var end = _output.Position;
        var packed = end - dataStart;
        if (!zip64 && (packed >= uint.MaxValue || size >= uint.MaxValue))
            throw new IOException($"“{name}” grew while it was compressed: try again.");

        // AE-2 keeps no CRC: the authentication code checks the data.
        var data = new EntryData(aes ? 0u : crc, packed, size);
        PatchLocal(offset, header, data, zip64);
        _output.Position = end;
        AddCentral(header, data, offset);
        return packed;
    }

    /// <summary>A file entry's header: deflate or stored, AES or not, Zip64 room or not.</summary>
    private EntryHeader FileHeader(string name, DateTime modified, int level, bool zip64)
    {
        var aes = _password is not null;
        var method = (ushort)(level == 0 ? 0 : 8);
        var version = (ushort)(
            aes ? 51
            : zip64 ? 45
            : 20
        );
        var flags = (ushort)(Utf8Flag | (aes ? EncryptedFlag : 0));
        return new EntryHeader(
            Encoding.UTF8.GetBytes(name),
            version,
            flags,
            aes ? AesMethod : method,
            method,
            modified,
            Folder: false
        );
    }

    /// <summary>Writes a new salt and the password's verifier; the cipher the entry's data then goes through.</summary>
    private AesCtrWriter StartEncryption()
    {
        var salt = RandomNumberGenerator.GetBytes(ZipEncryption.SaltLength(AesStrength));
        var keyLength = ZipEncryption.KeyLength(AesStrength);
        var keys = Rfc2898DeriveBytes.Pbkdf2(
            _password!,
            salt,
            ZipEncryption.AesIterations,
            HashAlgorithmName.SHA1,
            keyLength * 2 + ZipEncryption.AesVerifier
        );
        _output.Write(salt);
        _output.Write(keys.AsSpan(keyLength * 2, ZipEncryption.AesVerifier));
        return new AesCtrWriter(new KeptOpen(_output), keys[..keyLength], keys[keyLength..(keyLength * 2)]);
    }

    /// <summary>
    /// Copies <paramref name="input"/> into the zip (through the cipher when there is one), deflated unless the level
    /// is 0; the data's CRC and size.
    /// </summary>
    private async Task<(uint Crc, long Size)> WriteDataAsync(
        Stream input,
        AesCtrWriter? cipher,
        int level,
        Action<int>? read,
        CancellationToken cancel
    )
    {
        var crc = new System.IO.Hashing.Crc32();
        long size = 0;
        Stream sink = (Stream?)cipher ?? new KeptOpen(_output);
        var payloadStart = _output.Position;
        var deflate =
            level != 0
                ? new DeflateStream(sink, new ZLibCompressionOptions { CompressionLevel = level }, leaveOpen: true)
                : null;
        var top = deflate ?? sink;
        try
        {
            int count;
            while ((count = await input.ReadAsync(_buffer, cancel).ConfigureAwait(false)) > 0)
            {
                crc.Append(_buffer.AsSpan(0, count));
                size += count;
                await top.WriteAsync(_buffer.AsMemory(0, count), cancel).ConfigureAwait(false);
                read?.Invoke(count);
            }
        }
        finally
        {
            // Its last block goes out (the cipher under it stays open for its authentication code).
            if (deflate is not null)
                await deflate.DisposeAsync().ConfigureAwait(false);
        }
        // .NET writes nothing for no data; a deflate stream holds at least its last, empty block (7-Zip says so).
        if (deflate is not null && _output.Position == payloadStart)
            sink.Write([0x03, 0x00]);
        return (crc.GetCurrentHashAsUInt32(), size);
    }

    /// <summary>Writes the entry's CRC and sizes back into its local header (Zip64 sizes in its extra).</summary>
    private void PatchLocal(long offset, EntryHeader header, EntryData data, bool zip64)
    {
        _output.Position = offset + 14;
        Span<byte> sizes = stackalloc byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(sizes, data.Crc);
        BinaryPrimitives.WriteUInt32LittleEndian(sizes[4..], zip64 ? uint.MaxValue : (uint)data.Packed);
        BinaryPrimitives.WriteUInt32LittleEndian(sizes[8..], zip64 ? uint.MaxValue : (uint)data.Size);
        _output.Write(sizes);
        if (!zip64)
            return;
        // The Zip64 extra is the first: after the name and its 4-byte head.
        _output.Position = offset + 30 + header.Name.Length + 4;
        Span<byte> large = stackalloc byte[16];
        BinaryPrimitives.WriteInt64LittleEndian(large, data.Size);
        BinaryPrimitives.WriteInt64LittleEndian(large[8..], data.Packed);
        _output.Write(large);
    }

    /// <summary>Writes the central directory and its end: the zip is complete.</summary>
    public void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        var start = _output.Position;
        _directory.Position = 0;
        _directory.CopyTo(_output);
        var length = _output.Position - start;
        var end = _output.Position;
        var zip64 = _entries >= ushort.MaxValue || start >= uint.MaxValue || length >= uint.MaxValue;
        if (zip64)
        {
            Span<byte> record = stackalloc byte[56];
            BinaryPrimitives.WriteUInt32LittleEndian(record, End64Signature);
            BinaryPrimitives.WriteInt64LittleEndian(record[4..], 44);
            BinaryPrimitives.WriteUInt16LittleEndian(record[12..], 45);
            BinaryPrimitives.WriteUInt16LittleEndian(record[14..], 45);
            BinaryPrimitives.WriteInt64LittleEndian(record[24..], _entries);
            BinaryPrimitives.WriteInt64LittleEndian(record[32..], _entries);
            BinaryPrimitives.WriteInt64LittleEndian(record[40..], length);
            BinaryPrimitives.WriteInt64LittleEndian(record[48..], start);
            _output.Write(record);
            Span<byte> locator = stackalloc byte[20];
            BinaryPrimitives.WriteUInt32LittleEndian(locator, Locator64Signature);
            BinaryPrimitives.WriteInt64LittleEndian(locator[8..], end);
            BinaryPrimitives.WriteUInt32LittleEndian(locator[16..], 1);
            _output.Write(locator);
        }
        Span<byte> tail = stackalloc byte[22];
        BinaryPrimitives.WriteUInt32LittleEndian(tail, EndSignature);
        var count = (ushort)Math.Min(_entries, ushort.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(tail[8..], zip64 ? ushort.MaxValue : count);
        BinaryPrimitives.WriteUInt16LittleEndian(tail[10..], zip64 ? ushort.MaxValue : count);
        BinaryPrimitives.WriteUInt32LittleEndian(tail[12..], zip64 ? uint.MaxValue : (uint)length);
        BinaryPrimitives.WriteUInt32LittleEndian(tail[16..], zip64 ? uint.MaxValue : (uint)start);
        _output.Write(tail);
        _output.Flush();
    }

    /// <summary>Deletes the central directory kept aside while writing; the output stays open.</summary>
    public void Dispose() => _directory.Dispose();

    /// <inheritdoc cref="Dispose"/>
    public ValueTask DisposeAsync() => _directory.DisposeAsync();
}
