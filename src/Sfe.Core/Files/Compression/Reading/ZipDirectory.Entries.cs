using System.Buffers.Binary;
using System.Text;

namespace Otools.Net.Sfe.Core.Files.Compression.Reading;

/// <summary>The directory's records read as entries: their fields, extra fields, names and kinds.</summary>
internal sealed partial class ZipDirectory
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
    private static readonly Encoding Dos = CodePage437();

    /// <summary>The entries, as the directory lists them, read in one sequential pass.</summary>
    public IEnumerable<ArchiveEntry> Read(Stream stream, CancellationToken cancel)
    {
        var header = new byte[EntryLength];
        var name = new byte[ushort.MaxValue];
        var extra = new byte[ushort.MaxValue];
        stream.Position = Start;
        var position = Start;
        while (position < End)
        {
            cancel.ThrowIfCancellationRequested();
            if (End - position < EntryLength)
                throw new ArchiveException("The zip's directory is cut off: it is broken.");
            stream.ReadExactly(header);
            if (U32(header, 0) != EntrySignature)
                throw new ArchiveException("The zip's directory is damaged.");
            var record = CentralRecord.Of(header);
            position += EntryLength + record.NameLength + record.ExtraLength + record.CommentLength;
            if (position > End)
                throw new ArchiveException("The zip's directory is cut off: it is broken.");
            stream.ReadExactly(name, 0, record.NameLength);
            stream.ReadExactly(extra, 0, record.ExtraLength);
            if (record.CommentLength > 0)
                stream.Seek(record.CommentLength, SeekOrigin.Current);
            yield return EntryOf(WithExtra(record, extra), name);
        }
    }

    /// <summary>One record of the directory, as its fixed fields and then its extra fields give it.</summary>
    private sealed record CentralRecord
    {
        public int MadeBy { get; init; }
        public int Flags { get; init; }
        public int Method { get; init; }
        public int Time { get; init; }
        public uint Crc { get; init; }
        public long Packed { get; init; }
        public long Size { get; init; }
        public int NameLength { get; init; }
        public int ExtraLength { get; init; }
        public int CommentLength { get; init; }
        public uint Attributes { get; init; }
        public long Offset { get; init; }
        public DateTime? Modified { get; init; }
        public int? AesInfo { get; init; }

        public static CentralRecord Of(byte[] header) =>
            new()
            {
                MadeBy = U16(header, 4),
                Flags = U16(header, 8),
                Method = U16(header, 10),
                Time = U16(header, 12),
                Crc = U32(header, 16),
                Packed = U32(header, 20),
                Size = U32(header, 24),
                NameLength = U16(header, 28),
                ExtraLength = U16(header, 30),
                CommentLength = U16(header, 32),
                Attributes = U32(header, 38),
                Offset = U32(header, 42),
                Modified = DosTime(U16(header, 14), U16(header, 12)),
            };
    }

    /// <summary>The record with what its extra fields add: Zip64 sizes, the extended timestamp, WinZip AES.</summary>
    private static CentralRecord WithExtra(CentralRecord record, byte[] extra)
    {
        var at = 0;
        while (at + 4 <= record.ExtraLength)
        {
            int id = U16(extra, at),
                length = U16(extra, at + 2);
            var data = at + 4;
            if (data + length > record.ExtraLength)
                break;
            record = id switch
            {
                0x0001 => WithZip64(record, extra, data, data + length),
                0x5455 when length >= 5 && (extra[data] & 1) != 0 => WithUnixTime(record, extra, data),
                0x9901 when length >= 7 && extra[data + 2] == 'A' && extra[data + 3] == 'E' => record with
                {
                    // WinZip AES: the vendor version (AE-1, AE-2), the strength, and the method under the encryption.
                    AesInfo = (U16(extra, data) << 4) | extra[data + 4],
                    Method = U16(extra, data + 5),
                },
                _ => record,
            };
            at = data + length;
        }

        return record;
    }

    /// <summary>Zip64: the 8-byte values of the fields that are 0xFFFFFFFF, in this order.</summary>
    private static CentralRecord WithZip64(CentralRecord record, byte[] extra, int next, int end)
    {
        long size = record.Size,
            packed = record.Packed,
            offset = record.Offset;
        if (size == uint.MaxValue && next + 8 <= end)
        {
            size = Long(extra, next);
            next += 8;
        }
        if (packed == uint.MaxValue && next + 8 <= end)
        {
            packed = Long(extra, next);
            next += 8;
        }
        if (offset == uint.MaxValue && next + 8 <= end)
            offset = Long(extra, next);
        return record with { Size = size, Packed = packed, Offset = offset };
    }

    /// <summary>Extended timestamp: the modified time in UTC seconds, better than DOS' local 2-second time.</summary>
    private static CentralRecord WithUnixTime(CentralRecord record, byte[] extra, int data)
    {
        var seconds = BinaryPrimitives.ReadInt32LittleEndian(extra.AsSpan(data + 1));
        return record with
        {
            Modified = DateTime.SpecifyKind(
                DateTime.UnixEpoch.AddSeconds(seconds).ToLocalTime(),
                DateTimeKind.Unspecified
            ),
        };
    }

    private ArchiveEntry EntryOf(CentralRecord record, byte[] name)
    {
        var text = DecodeName(name.AsSpan(0, record.NameLength), (record.Flags & 0x0800) != 0);
        var encrypted = (record.Flags & 1) != 0;
        var cipher =
            !encrypted ? ZipCipher.None
            : record.AesInfo is null ? ZipCipher.ZipCrypto
            : ZipCipher.Aes;
        // ZipCrypto's check byte: the CRC's high byte, or the time's when the sizes follow the data (flag 3).
        var cipherInfo = cipher switch
        {
            ZipCipher.Aes => record.AesInfo!.Value,
            ZipCipher.ZipCrypto => (record.Flags & 8) != 0 ? (record.Time >> 8) & 0xFF : (int)(record.Crc >> 24),
            _ => 0,
        };
        return new ArchiveEntry(
            text,
            KindOf(text, record.MadeBy, record.Attributes),
            record.Size,
            record.Packed,
            record.Modified,
            Encrypted: encrypted,
            Locator: record.Offset + Shift,
            Method: record.Method,
            Crc: record.Crc,
            Cipher: cipher,
            CipherInfo: cipherInfo
        );
    }

    private static ArchiveEntryKind KindOf(string name, int madeBy, uint attributes)
    {
        if (name.EndsWith('/') || name.EndsWith('\\'))
            return ArchiveEntryKind.Folder;
        if (madeBy >> 8 == 3)
        {
            // Made on Unix: the upper half holds the file's mode.
            return ((attributes >> 16) & 0xF000) switch
            {
                0xA000 => ArchiveEntryKind.Link,
                0x4000 => ArchiveEntryKind.Folder,
                0x8000 or 0 => ArchiveEntryKind.File,
                _ => ArchiveEntryKind.Other,
            };
        }
        return (attributes & 0x10) != 0 ? ArchiveEntryKind.Folder : ArchiveEntryKind.File;
    }

    /// <summary>
    /// UTF-8 when flagged; otherwise UTF-8 when the bytes are valid UTF-8 (macOS and many tools write it unflagged),
    /// else code page 437, as the format says.
    /// </summary>
    private static string DecodeName(ReadOnlySpan<byte> bytes, bool utf8)
    {
        if (utf8 || !bytes.ContainsAnyInRange((byte)0x80, (byte)0xFF))
            return Encoding.UTF8.GetString(bytes);
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Dos.GetString(bytes);
        }
    }

    private static DateTime? DosTime(int date, int time)
    {
        int day = date & 31,
            month = (date >> 5) & 15,
            year = 1980 + (date >> 9);
        int second = (time & 31) * 2,
            minute = (time >> 5) & 63,
            hour = time >> 11;
        if (
            day == 0
            || month is 0 or > 12
            || day > DateTime.DaysInMonth(year, month)
            || hour > 23
            || minute > 59
            || second > 59
        )
        {
            return null;
        }

        return new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
    }

    private static Encoding CodePage437()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(437);
    }
}
