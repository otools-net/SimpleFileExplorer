using System.Buffers.Binary;
using System.IO.Compression;

namespace Otools.Net.Sfe.Core.Files.Compression.Reading;

/// <summary>
/// A zip's central directory, read record after record (never <see cref="ZipArchive"/>: it keeps every entry as an
/// object, gigabytes for millions of entries). Memory stays flat whatever the count; each entry keeps the offset of
/// its local header, so <see cref="OpenEntry"/> reaches it with one seek.
/// </summary>
internal sealed partial class ZipDirectory
{
    private const uint EndSignature = 0x06054b50;
    private const uint Zip64LocatorSignature = 0x07064b50;
    private const uint Zip64EndSignature = 0x06064b50;
    private const uint EntrySignature = 0x02014b50;
    private const uint LocalSignature = 0x04034b50;
    private const int EndLength = 22;
    private const int EntryLength = 46;
    private const int LocalLength = 30;
    private const int Zip64LocatorLength = 20;
    private const int Zip64EndLength = 56;

    /// <summary>Where the directory starts in the file (any data prepended to the zip counted).</summary>
    public long Start { get; private init; }

    /// <summary>Where it ends: the (Zip64) end record.</summary>
    public long End { get; private init; }

    /// <summary>
    /// Bytes added before the zip (a self-extracting stub): every offset of the directory is shifted by it.
    /// </summary>
    public long Shift { get; private init; }

    /// <summary>
    /// The count the end record claims (may be wrong past 65 535 without Zip64: never relied on to read).
    /// </summary>
    public long DeclaredCount { get; private init; }

    /// <summary>Finds the end record (within the last 64 KB: its comment) and the directory it describes.</summary>
    public static ZipDirectory Locate(Stream stream)
    {
        var end = EndRecord.Find(stream);
        if (end.At >= Zip64LocatorLength && ReadU32(stream, end.At - Zip64LocatorLength) == Zip64LocatorSignature)
            end = EndRecord.Zip64(stream, end.At);
        return Checked(end);
    }

    private static ZipDirectory Checked(EndRecord end)
    {
        if (end.Disk != 0 || end.DirectoryDisk != 0)
            throw new ArchiveException("The zip is split into several files (.z01, .z02…): SFE reads only whole zips.");
        var start = end.At - end.Size;
        if (start < 0)
            throw new ArchiveException("The zip's directory claims to be larger than the file: it is broken.");
        var shift = start - end.Offset;
        if (shift < 0)
            throw new ArchiveException("The zip's directory is not where it says: it is broken.");
        if (end.Count > end.Size / EntryLength)
            throw new ArchiveException("The zip's directory claims more entries than it can hold: it is broken.");
        return new ZipDirectory
        {
            Start = start,
            End = end.At,
            Shift = shift,
            DeclaredCount = end.Count,
        };
    }

    /// <summary>What the (Zip64) end record says of the directory, and where it is: the directory's end.</summary>
    private sealed record EndRecord(long Disk, long DirectoryDisk, long Count, long Size, long Offset, long At)
    {
        public static EndRecord Find(Stream stream)
        {
            var length = stream.Length;
            if (length < EndLength)
                throw new ArchiveException("The file is too short to be a zip.");
            var tail = new byte[(int)Math.Min(length, EndLength + ushort.MaxValue)];
            stream.Position = length - tail.Length;
            stream.ReadExactly(tail);
            var at = LastIn(tail);
            if (at < 0)
                throw new ArchiveException("The zip has no directory: it is broken or cut off.");
            return new EndRecord(
                Disk: U16(tail, at + 4),
                DirectoryDisk: U16(tail, at + 6),
                Count: U16(tail, at + 10),
                Size: U32(tail, at + 12),
                Offset: U32(tail, at + 16),
                At: length - tail.Length + at
            );
        }

        public static EndRecord Zip64(Stream stream, long endPosition)
        {
            var at = Zip64At(stream, endPosition);
            var record = new byte[Zip64EndLength];
            stream.Position = at;
            stream.ReadExactly(record);
            return new EndRecord(
                Disk: U32(record, 16),
                DirectoryDisk: U32(record, 20),
                Count: Long(record, 32),
                Size: Long(record, 40),
                Offset: Long(record, 48),
                At: at
            );
        }

        /// <summary>The last end record whose comment fits in the file.</summary>
        private static int LastIn(byte[] tail)
        {
            for (var i = tail.Length - EndLength; i >= 0; i--)
            {
                if (U32(tail, i) == EndSignature && i + EndLength + U16(tail, i + 20) <= tail.Length)
                    return i;
            }
            return -1;
        }

        private static long Zip64At(Stream stream, long endPosition)
        {
            var locator = new byte[Zip64LocatorLength];
            stream.Position = endPosition - Zip64LocatorLength;
            stream.ReadExactly(locator);
            var at = (long)U64(locator, 8);
            // Data prepended to the zip shifts this offset too: the record is usually right before the locator.
            if (at < 0 || at > stream.Length - Zip64EndLength || ReadU32(stream, at) != Zip64EndSignature)
                at = endPosition - Zip64LocatorLength - Zip64EndLength;
            if (at < 0 || ReadU32(stream, at) != Zip64EndSignature)
                throw new ArchiveException("The zip's Zip64 directory is missing: it is broken.");
            return at;
        }
    }

    private static uint ReadU32(Stream stream, long position)
    {
        Span<byte> bytes = stackalloc byte[4];
        stream.Position = position;
        return stream.ReadAtLeast(bytes, 4, throwOnEndOfStream: false) == 4
            ? BinaryPrimitives.ReadUInt32LittleEndian(bytes)
            : 0;
    }

    private static ushort U16(byte[] bytes, int at) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(at));

    private static uint U32(byte[] bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));

    private static ulong U64(byte[] bytes, int at) => BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(at));

    private static long Long(byte[] bytes, int at) => (long)Math.Min(U64(bytes, at), long.MaxValue);
}
