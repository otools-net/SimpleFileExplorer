using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

namespace Otools.Net.Sfe.Core.Pictures.Raw;

/// <summary>
/// Finds and reads the full-size JPEG preview cameras store in their RAW files (CR2, CR3, NEF, ARW, DNG, RAF): the
/// largest baseline or progressive JPEG the file points to. The RAW data itself is never decoded. Reads are bounded
/// (<see cref="MaxMetadataBytes"/> and <see cref="Timeout"/> to find it, <see cref="MaxPreviewBytes"/> for the
/// JPEG): a malformed file gives no preview, never a stalled scan.
/// </summary>
public sealed class RawPreviews(ILogger<RawPreviews> logger)
{
    /// <summary>Bytes read at most to find the preview (the IFDs, the JPEGs' headers).</summary>
    internal long MaxMetadataBytes { get; init; } = 16L << 20;

    /// <summary>The largest preview read: a 100-megapixel camera's JPEG is ~30 MB.</summary>
    internal long MaxPreviewBytes { get; init; } = 64L << 20;

    /// <summary>Longest finding the preview may take.</summary>
    internal TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The preview of the RAW file at <paramref name="fullPath"/>; null when it has none SFE can show.
    /// </summary>
    /// <exception cref="IOException">The file can't be opened now.</exception>
    public RawPreview? Find(string fullPath)
    {
        using var file = Open(fullPath);
        return Find(file, Path.GetExtension(fullPath), fullPath);
    }

    /// <summary>The preview's bytes, as stored; null when the file changed and it is no longer a JPEG there.</summary>
    /// <exception cref="IOException">The file can't be read now.</exception>
    public byte[]? Read(string fullPath, RawPreview preview)
    {
        using var file = Open(fullPath);
        if (preview.Offset + preview.Length > file.Length)
            return null;
        var bytes = new byte[preview.Length];
        file.Position = preview.Offset;
        file.ReadExactly(bytes);
        return JpegFrame.Read(bytes.AsSpan(0, (int)Math.Min(bytes.Length, JpegFrame.HeadBytes))) is { IsPicture: true }
            ? bytes
            : null;
    }

    /// <summary>The preview in <paramref name="file"/>, a RAW file of this extension.</summary>
    internal RawPreview? Find(Stream file, string extension, string label)
    {
        var deadline = Environment.TickCount64 + (long)Timeout.TotalMilliseconds;
        var bounded = new BoundedReadStream(file, MaxMetadataBytes, deadline);
        try
        {
            var (places, orientation) = Places(bounded, extension);
            return Largest(bounded, places, orientation);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // MetadataExtractor and the box readers throw for a file cut short or malformed: no preview.
            logger.LogDebug(ex, "No preview found in {File}", label);
            return null;
        }
    }

    private static (List<(long Offset, long Length)> Places, int Orientation) Places(Stream file, string extension)
    {
        switch (extension.TrimStart('.').ToLowerInvariant())
        {
            case "cr3":
                return Cr3Previews.Find(file) ?? ([], 1);
            case "raf":
                // The orientation is in the JPEG's own EXIF, read with its frame (Largest).
                return RafPreviews.Find(file) is { } place ? ([place], 0) : ([], 1);
            default:
                file.Position = 0;
                return TiffPreviews.Find(file);
        }
    }

    /// <summary>
    /// The largest of the JPEGs at <paramref name="places"/> a browser can show; <paramref name="orientation"/> 0 takes
    /// the JPEG's own.
    /// </summary>
    private RawPreview? Largest(Stream file, List<(long Offset, long Length)> places, int orientation)
    {
        RawPreview? best = null;
        var head = new byte[JpegFrame.HeadBytes];
        foreach (var (offset, length) in places.Distinct())
        {
            if (offset < 0 || length < 4 || length > MaxPreviewBytes || offset + length > file.Length)
                continue;
            file.Position = offset;
            var read = file.ReadAtLeast(head, (int)Math.Min(head.Length, length), throwOnEndOfStream: false);
            if (JpegFrame.Read(head.AsSpan(0, read)) is not { IsPicture: true } frame)
                continue;
            if (best is not null && (long)frame.Width * frame.Height <= (long)best.Width * best.Height)
                continue;
            var turn = orientation > 0 ? orientation : JpegOrientation.Read(head.AsSpan(0, read));
            best = new RawPreview(offset, length, frame.Width, frame.Height, turn);
        }

        return best;
    }

    private static FileStream Open(string fullPath) =>
        new(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 16 << 10);
}
