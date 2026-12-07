using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Reading;

namespace Otools.Net.Sfe.Core.Pictures.Comics;

/// <summary>
/// The cover of a comic book (agents/docs/features/comic-reader.md): its first page in reading order
/// (<see cref="ComicPageOrder"/>), taken out of the archive without unpacking anything else, as ffmpeg's input for its
/// thumbnail. Bounded: the first <see cref="MaxEntries"/> entries looked at, a page of at most
/// <see cref="MaxPageBytes"/>, at most <see cref="MaxSkippedBytes"/> of the pages before it unpacked to reach it (a
/// solid 7z or rar); an archive that lies about a size or can't be read gives none.
/// </summary>
public static class ComicCovers
{
    /// <summary>Entries of the archive looked at, at most: a comic has a few hundred pages.</summary>
    public const int MaxEntries = 10_000;

    /// <summary>The largest page read for a cover.</summary>
    public const int MaxPageBytes = 32 * 1024 * 1024;

    /// <summary>Bytes of the entries before the cover a solid archive may unpack to reach it.</summary>
    public const long MaxSkippedBytes = 256L * 1024 * 1024;

    /// <summary>
    /// The cover of the comic at <paramref name="fullPath"/> as ffmpeg's input; null when it is no comic SFE reads,
    /// holds no page, or its first page is too large, encrypted or not a JPEG, PNG, GIF, WebP or BMP picture.
    /// </summary>
    /// <exception cref="IOException">The file can't be opened now.</exception>
    public static PictureSource? Find(string fullPath)
    {
        if (!ComicFormats.IsComic(Path.GetExtension(fullPath)) || ArchiveFormats.Detect(fullPath) is not { } format)
            return null;
        if (format == ArchiveFormat.Single)
            return null;
        try
        {
            return FirstPage(fullPath, format) is { } page && Read(fullPath, format, page) is { } bytes
                ? Source(bytes)
                : null;
        }
        catch (ArchiveException)
        {
            return null;
        }
    }

    /// <summary>The first page in reading order among the first entries; null when there is none.</summary>
    private static ArchiveEntry? FirstPage(string fullPath, ArchiveFormat format)
    {
        ArchiveEntry? first = null;
        foreach (var entry in ArchiveReader.ReadEntries(fullPath, format).Take(MaxEntries))
        {
            if (entry.Kind != ArchiveEntryKind.File || !ComicFormats.IsPage(entry.Name))
                continue;
            if (first is null || ComicPageOrder.Instance.Compare(entry.Name, first.Name) < 0)
                first = entry;
        }
        return first;
    }

    /// <summary>
    /// The page's data, held to its declared size by the archive reading (one byte more is refused there); null when
    /// it is encrypted, says to be larger than <see cref="MaxPageBytes"/>, or holds less than it says.
    /// </summary>
    private static byte[]? Read(string fullPath, ArchiveFormat format, ArchiveEntry page)
    {
        if (page.Encrypted || page.Size is <= 0 or > MaxPageBytes)
            return null;
        using var data = ArchiveReader.OpenEntry(fullPath, format, page, limits: new EntryLimits(MaxSkippedBytes));
        var buffer = new byte[page.Size];
        var read = 0;
        while (read < buffer.Length)
        {
            var count = data.Read(buffer, read, buffer.Length - read);
            if (count == 0)
                break;
            read += count;
        }
        return read == buffer.Length ? buffer : null;
    }

    /// <summary>
    /// The picture as ffmpeg reads it from its standard input, by its first bytes; null for another kind.
    /// </summary>
    internal static PictureSource? Source(byte[] bytes)
    {
        if (PipeFormat(bytes) is not { } format)
            return null;
        // Pipe readers without a parser cut their input into small packets: one frame of the whole size.
        return PictureSource.Of(bytes, format, "-frame_size", bytes.Length.ToString());
    }

    private static string? PipeFormat(byte[] bytes) =>
        bytes switch
        {
            [0xFF, 0xD8, 0xFF, ..] => "jpeg_pipe",
            [0x89, (byte)'P', (byte)'N', (byte)'G', ..] => "png_pipe",
            [(byte)'G', (byte)'I', (byte)'F', (byte)'8', ..] => "gif_pipe",
            [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] =>
                "webp_pipe",
            [(byte)'B', (byte)'M', ..] => "bmp_pipe",
            _ => null,
        };
}
