using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Files.Compression.Writing;

/// <summary>The zip's records: local headers, central records, their extra fields and DOS times.</summary>
public sealed partial class ZipWriter
{
    /// <summary>A local header, its CRC and sizes zero until <see cref="PatchLocal"/> writes them back.</summary>
    private void WriteLocal(EntryHeader entry, byte[] extra, bool zip64)
    {
        Span<byte> header = stackalloc byte[30];
        BinaryPrimitives.WriteUInt32LittleEndian(header, LocalSignature);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], entry.Version);
        BinaryPrimitives.WriteUInt16LittleEndian(header[6..], entry.Flags);
        BinaryPrimitives.WriteUInt16LittleEndian(header[8..], entry.Method);
        var (time, date) = DosTime(entry.Modified);
        BinaryPrimitives.WriteUInt16LittleEndian(header[10..], time);
        BinaryPrimitives.WriteUInt16LittleEndian(header[12..], date);
        BinaryPrimitives.WriteUInt32LittleEndian(header[14..], 0);
        BinaryPrimitives.WriteUInt32LittleEndian(header[18..], zip64 ? uint.MaxValue : 0u);
        BinaryPrimitives.WriteUInt32LittleEndian(header[22..], zip64 ? uint.MaxValue : 0u);
        BinaryPrimitives.WriteUInt16LittleEndian(header[26..], (ushort)entry.Name.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(header[28..], (ushort)extra.Length);
        _output.Write(header);
        _output.Write(entry.Name);
        _output.Write(extra);
    }

    /// <summary>The entry's record of the central directory (kept in the temporary file until the end).</summary>
    private void AddCentral(EntryHeader entry, EntryData data, long offset)
    {
        var largeSize = data.Size >= uint.MaxValue || data.Packed >= uint.MaxValue;
        var largeOffset = offset >= uint.MaxValue;
        var extra = new List<byte>();
        if (largeSize || largeOffset)
        {
            var fields = new List<byte>();
            if (largeSize)
            {
                fields.AddRange(BitConverter.GetBytes(data.Size));
                fields.AddRange(BitConverter.GetBytes(data.Packed));
            }
            if (largeOffset)
                fields.AddRange(BitConverter.GetBytes(offset));
            extra.AddRange(BitConverter.GetBytes((ushort)0x0001));
            extra.AddRange(BitConverter.GetBytes((ushort)fields.Count));
            extra.AddRange(fields);
        }
        var aes = (entry.Flags & EncryptedFlag) != 0;
        extra.AddRange(Extras(zip64: false, entry.Modified, aes, entry.DataMethod));
        var version = largeSize || largeOffset ? Math.Max(entry.Version, (ushort)45) : entry.Version;

        Span<byte> record = stackalloc byte[46];
        BinaryPrimitives.WriteUInt32LittleEndian(record, CentralSignature);
        BinaryPrimitives.WriteUInt16LittleEndian(record[4..], 63); // made by: MS-DOS attributes, spec 6.3
        BinaryPrimitives.WriteUInt16LittleEndian(record[6..], version);
        BinaryPrimitives.WriteUInt16LittleEndian(record[8..], entry.Flags);
        BinaryPrimitives.WriteUInt16LittleEndian(record[10..], entry.Method);
        var (time, date) = DosTime(entry.Modified);
        BinaryPrimitives.WriteUInt16LittleEndian(record[12..], time);
        BinaryPrimitives.WriteUInt16LittleEndian(record[14..], date);
        BinaryPrimitives.WriteUInt32LittleEndian(record[16..], data.Crc);
        BinaryPrimitives.WriteUInt32LittleEndian(record[20..], largeSize ? uint.MaxValue : (uint)data.Packed);
        BinaryPrimitives.WriteUInt32LittleEndian(record[24..], largeSize ? uint.MaxValue : (uint)data.Size);
        BinaryPrimitives.WriteUInt16LittleEndian(record[28..], (ushort)entry.Name.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(record[30..], (ushort)extra.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(record[38..], entry.Folder ? 0x10u : 0x20u);
        BinaryPrimitives.WriteUInt32LittleEndian(record[42..], largeOffset ? uint.MaxValue : (uint)offset);
        _directory.Write(record);
        _directory.Write(entry.Name);
        _directory.Write(extra.ToArray());
        _entries++;
    }

    /// <summary>What an entry's local header and its central record share.</summary>
    /// <param name="Name">UTF-8; a folder's ends with <c>/</c>.</param>
    /// <param name="Version">The zip version needed to extract it.</param>
    /// <param name="Flags">The general purpose flags (UTF-8 names, encryption, data descriptor).</param>
    /// <param name="Method">As written in the headers: 99 for AES.</param>
    /// <param name="DataMethod">The data's: 0 stored, 8 deflate (named in AES' extra field).</param>
    /// <param name="Modified">The modified time written (DOS date and time, and the extended timestamp).</param>
    /// <param name="Folder">A folder, not a file.</param>
    private readonly record struct EntryHeader(
        byte[] Name,
        ushort Version,
        ushort Flags,
        ushort Method,
        ushort DataMethod,
        DateTime Modified,
        bool Folder
    );

    /// <summary>An entry's data once written: its CRC (0 with AES), its bytes in the zip and its size.</summary>
    private readonly record struct EntryData(uint Crc, long Packed, long Size);

    /// <summary>
    /// The extra fields: Zip64 room (local headers that may need it), the time in UTC, AES' description.
    /// </summary>
    private static byte[] Extras(bool zip64, DateTime modified, bool aes, ushort method)
    {
        var extra = new List<byte>(32);
        if (zip64)
        {
            extra.AddRange(BitConverter.GetBytes((ushort)0x0001));
            extra.AddRange(BitConverter.GetBytes((ushort)16));
            extra.AddRange(new byte[16]);
        }
        // Extended timestamp: the modification time, seconds since 1970 in UTC.
        var seconds = (long)
            Math.Clamp((modified.ToUniversalTime() - DateTime.UnixEpoch).TotalSeconds, 0, uint.MaxValue);
        extra.AddRange(BitConverter.GetBytes((ushort)0x5455));
        extra.AddRange(BitConverter.GetBytes((ushort)5));
        extra.Add(1);
        extra.AddRange(BitConverter.GetBytes((uint)seconds));
        if (aes)
        {
            extra.AddRange(BitConverter.GetBytes((ushort)0x9901));
            extra.AddRange(BitConverter.GetBytes((ushort)7));
            extra.AddRange(BitConverter.GetBytes((ushort)2)); // AE-2
            extra.Add((byte)'A');
            extra.Add((byte)'E');
            extra.Add(AesStrength);
            extra.AddRange(BitConverter.GetBytes(method));
        }
        return [.. extra];
    }

    /// <summary>The DOS time and date of a zip (local time, 2-second steps, 1980 to 2107).</summary>
    private static (ushort Time, ushort Date) DosTime(DateTime modified)
    {
        var local = modified.Kind == DateTimeKind.Utc ? modified.ToLocalTime() : modified;
        if (local.Year < 1980)
            local = new DateTime(1980, 1, 1);
        else if (local.Year > 2107)
            local = new DateTime(2107, 12, 31, 23, 59, 58);
        return (
            (ushort)((local.Hour << 11) | (local.Minute << 5) | (local.Second / 2)),
            (ushort)(((local.Year - 1980) << 9) | (local.Month << 5) | local.Day)
        );
    }
}
