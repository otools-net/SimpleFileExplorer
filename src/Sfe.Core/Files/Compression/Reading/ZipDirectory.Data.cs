using System.Buffers.Binary;
using System.IO.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Streams;

namespace Otools.Net.Sfe.Core.Files.Compression.Reading;

/// <summary>An entry's data: where a stored one lies, and the stream reading any of them.</summary>
internal sealed partial class ZipDirectory
{
    /// <summary>
    /// Where a stored, unencrypted entry's bytes are in the zip (they are its data as they are): served as a slice of
    /// the file, with Range (a video seeks in it); null for any other entry.
    /// </summary>
    public (long Start, long Length)? StoredRange(Stream stream, ArchiveEntry entry)
    {
        if (entry.Encrypted || entry.Method != 0 || entry.Packed != entry.Size || entry.Kind != ArchiveEntryKind.File)
            return null;
        if (entry.Locator < 0 || entry.Locator > Start - LocalLength)
            throw new ArchiveException("An entry of the zip points outside of it: the archive is broken.");
        var local = new byte[LocalLength];
        stream.Position = entry.Locator;
        stream.ReadExactly(local);
        if (U32(local, 0) != LocalSignature)
            throw new ArchiveException("An entry of the zip is damaged.");
        var dataStart = entry.Locator + LocalLength + U16(local, 26) + U16(local, 28);
        if (entry.Size < 0 || dataStart + entry.Size > Start)
            throw new ArchiveException("An entry of the zip runs past its data: the archive is broken.");
        return (dataStart, entry.Size);
    }

    /// <summary>
    /// The data of <paramref name="entry"/>, decrypted with <paramref name="password"/> when it is encrypted,
    /// decompressed and held to its declared size. Stored and deflated entries (nearly every zip); others answer that
    /// the method isn't read.
    /// </summary>
    public Stream OpenEntry(Stream stream, ArchiveEntry entry, string? password = null)
    {
        if (entry.Encrypted && entry.Cipher == ZipCipher.None)
            throw new ArchiveException("This entry is encrypted in a way SFE doesn't read.");
        if (entry.Locator < 0 || entry.Locator > Start - LocalLength)
            throw new ArchiveException("An entry of the zip points outside of it: the archive is broken.");
        var local = new byte[LocalLength];
        stream.Position = entry.Locator;
        stream.ReadExactly(local);
        if (U32(local, 0) != LocalSignature)
            throw new ArchiveException("An entry of the zip is damaged.");
        var dataStart = entry.Locator + LocalLength + U16(local, 26) + U16(local, 28);
        // An entry's data never runs into the directory (overlapping entries are how some zip bombs multiply).
        if (entry.Packed < 0 || dataStart + entry.Packed > Start)
            throw new ArchiveException("An entry of the zip runs past its data: the archive is broken.");
        Stream packed = new WindowStream(stream, dataStart, entry.Packed);
        if (entry.Encrypted)
            packed = ZipEncryption.Decrypt(packed, entry, password);
        // What encryption adds to the packed size: a stored entry's data is its size once that is taken off.
        var overhead = entry.Cipher switch
        {
            ZipCipher.ZipCrypto => ZipEncryption.ZipCryptoHeader,
            ZipCipher.Aes => ZipEncryption.SaltLength(entry.CipherInfo & 0xF)
                + ZipEncryption.AesVerifier
                + ZipEncryption.AesAuthCode,
            _ => 0,
        };
        Stream data = entry.Method switch
        {
            0 when entry.Packed - overhead == entry.Size => packed,
            0 => throw new ArchiveException("A stored entry of the zip has two sizes: the archive is broken."),
            8 => new DeflateStream(packed, CompressionMode.Decompress),
            _ => OtherMethod(packed, entry),
        };
        // Every entry's CRC is checked at its end (a damaged archive is never a file written whole), but AE-2's, which
        // keeps none (its HMAC checks it). A wrong ZipCrypto password passes its check byte 1 time in 256.
        if (entry.Cipher != ZipCipher.Aes || entry.CipherInfo >> 4 == 1)
            data = new CrcCheckStream(data, entry.Crc, entry.Encrypted);
        return new DeclaredSizeStream(data, entry.Size);
    }

    /// <summary>
    /// The decoders of the methods zips use besides stored and deflate (SharpCompress'): Deflate64 (Windows' zips of
    /// files over 2 GB), BZip2, LZMA (after zip's 4-byte header: its version, then its 5 properties), Zstandard, XZ and
    /// PPMd (its 2 bytes of order and memory). Each reads only the entry's packed window.
    /// </summary>
    private static Stream OtherMethod(Stream packed, ArchiveEntry entry)
    {
        switch (entry.Method)
        {
            case 9:
                return new SharpCompress.Compressors.Deflate64.Deflate64Stream(
                    packed,
                    SharpCompress.Compressors.CompressionMode.Decompress
                );
            case 12:
                return SharpCompress.Compressors.BZip2.BZip2Stream.Create(
                    packed,
                    SharpCompress.Compressors.CompressionMode.Decompress,
                    decompressConcatenated: false
                );
            case 14:
            {
                Span<byte> header = stackalloc byte[4];
                packed.ReadExactly(header);
                var length = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
                if (length is < 5 or > 64)
                    throw new ArchiveException("An LZMA entry of the zip is damaged.");
                var properties = new byte[length];
                packed.ReadExactly(properties);
                return SharpCompress.Compressors.LZMA.LzmaStream.Create(
                    properties,
                    packed,
                    entry.Packed - 4 - length,
                    entry.Size
                );
            }
            case 93:
                return new SharpCompress.Compressors.ZStandard.DecompressionStream(packed);
            case 95:
                return new SharpCompress.Compressors.Xz.XZStream(packed);
            case 98:
            {
                var properties = new byte[2];
                packed.ReadExactly(properties);
                return SharpCompress.Compressors.PPMd.PpmdStream.Create(
                    new SharpCompress.Compressors.PPMd.PpmdProperties(properties),
                    packed,
                    false
                );
            }
            default:
                throw new ArchiveException($"This entry uses a compression method SFE doesn't read ({entry.Method}).");
        }
    }
}
