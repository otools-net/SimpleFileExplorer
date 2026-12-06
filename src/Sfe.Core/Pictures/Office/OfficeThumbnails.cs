using System.Xml;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Reading;

namespace Otools.Net.Sfe.Core.Pictures.Office;

/// <summary>
/// Finds the thumbnail that the program which saved an office document stored in it
/// (agents/docs/features/office-previews.md), through SFE's own zip reading: the package relationship
/// <c>…/metadata/thumbnail</c> of Office Open XML (ECMA-376 part 2; <c>docProps/thumbnail.jpeg</c> when the
/// relationships name none), <c>Thumbnails/thumbnail.png</c> of OpenDocument. Bounded: a few entries read, a small
/// picture, a zip bomb answers nothing.
/// </summary>
public static class OfficeThumbnails
{
    /// <summary>The largest thumbnail read (they weigh a few KB to a few hundred).</summary>
    public const int MaxThumbnailBytes = 4 * 1024 * 1024;

    /// <summary>The largest relationships part read (a few hundred bytes in practice).</summary>
    public const int MaxRelationshipsBytes = 64 * 1024;

    /// <summary>Entries of the zip looked at, at most: a document listing more is not looked into further.</summary>
    public const int MaxEntries = 10_000;

    private const string RelationshipsPart = "_rels/.rels";
    private const string OpenXmlDefault = "docProps/thumbnail.jpeg";
    private const string OpenDocumentPart = "Thumbnails/thumbnail.png";
    private const string ThumbnailType = "/metadata/thumbnail";

    /// <summary>
    /// The thumbnail of the document at <paramref name="fullPath"/>; null when it is no office document, holds none
    /// (or one in another format than JPEG and PNG, such as the EMF that Word may write), or is malformed.
    /// </summary>
    /// <exception cref="IOException">The file can't be opened now.</exception>
    public static OfficeThumbnail? Find(string fullPath)
    {
        var extension = Path.GetExtension(fullPath);
        if (!OfficeFormats.IsOffice(extension) || ArchiveFormats.Detect(fullPath) != ArchiveFormat.Zip)
            return null;
        try
        {
            var entries = Entries(fullPath);
            var name = OfficeFormats.IsOpenDocument(extension) ? OpenDocumentPart : OpenXmlPart(fullPath, entries);
            return name is not null && entries.TryGetValue(name, out var entry) ? Read(fullPath, entry) : null;
        }
        catch (ArchiveException)
        {
            return null;
        }
    }

    /// <summary>The zip's files by name (case ignored), at most <see cref="MaxEntries"/> looked at.</summary>
    private static Dictionary<string, ArchiveEntry> Entries(string fullPath)
    {
        var entries = new Dictionary<string, ArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in ArchiveReader.ReadEntries(fullPath, ArchiveFormat.Zip).Take(MaxEntries))
        {
            if (entry.Kind == ArchiveEntryKind.File && !entry.Encrypted)
                entries.TryAdd(entry.Name.Replace('\\', '/').TrimStart('/'), entry);
        }
        return entries;
    }

    /// <summary>The part the package's relationships name as its thumbnail, else the usual one.</summary>
    private static string? OpenXmlPart(string fullPath, Dictionary<string, ArchiveEntry> entries)
    {
        if (!entries.TryGetValue(RelationshipsPart, out var relationships))
            return OpenXmlDefault;
        var bytes = ReadBounded(fullPath, relationships, MaxRelationshipsBytes);
        return bytes is null ? OpenXmlDefault : ThumbnailTarget(bytes) ?? OpenXmlDefault;
    }

    /// <summary>The target of the thumbnail relationship in a relationships part; null when there is none.</summary>
    internal static string? ThumbnailTarget(byte[] relationships)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxRelationshipsBytes,
            IgnoreComments = true,
        };
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(relationships), settings);
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "Relationship")
                    continue;
                var type = reader.GetAttribute("Type");
                var target = reader.GetAttribute("Target");
                if (type?.EndsWith(ThumbnailType, StringComparison.Ordinal) == true && !string.IsNullOrEmpty(target))
                    return target.TrimStart('/');
            }
        }
        catch (XmlException)
        {
            // A malformed part names nothing.
        }
        return null;
    }

    private static OfficeThumbnail? Read(string fullPath, ArchiveEntry entry)
    {
        if (ReadBounded(fullPath, entry, MaxThumbnailBytes) is not { } bytes)
            return null;
        if (IsJpeg(bytes))
            return new OfficeThumbnail(bytes, "jpeg_pipe");
        return IsPng(bytes) ? new OfficeThumbnail(bytes, "png_pipe") : null;
    }

    /// <summary>
    /// The data of <paramref name="entry"/>; null when it says to be larger than <paramref name="limit"/>. The reading
    /// stops one byte past the declared size: an entry holding more than it declares (a zip bomb) is refused by the
    /// zip reading (<see cref="ArchiveException"/>), never read whole.
    /// </summary>
    private static byte[]? ReadBounded(string fullPath, ArchiveEntry entry, int limit)
    {
        if (entry.Size > limit || entry.Size < 0)
            return null;
        using var data = ArchiveReader.OpenEntry(fullPath, ArchiveFormat.Zip, entry);
        var buffer = new byte[entry.Size + 1];
        var read = 0;
        while (read < buffer.Length)
        {
            var count = data.Read(buffer, read, buffer.Length - read);
            if (count == 0)
                break;
            read += count;
        }
        return read > entry.Size ? null : buffer[..read];
    }

    private static bool IsJpeg(byte[] bytes) => bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8;

    private static bool IsPng(byte[] bytes) =>
        bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == (byte)'P' && bytes[2] == (byte)'N' && bytes[3] == (byte)'G';
}
