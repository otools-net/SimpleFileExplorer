namespace Otools.Net.Sfe.Core.Pictures;

/// <summary>
/// The picture formats browsers can't show that SFE shows through a picture of its own
/// (agents/docs/features/heic-and-raw.md): HEIC/HEIF, decoded by ffmpeg from the HEVC pictures SFE takes out of the
/// file, and camera RAW files, through the full-size JPEG preview cameras store in them.
/// </summary>
public static class PictureFormats
{
    /// <summary>HEIF pictures (HEVC coded): iPhones and many Android phones.</summary>
    private static readonly string[] HeifExtensions = ["heic", "heif", "hif"];

    /// <summary>Camera RAW files that carry a JPEG preview: Canon, Nikon, Sony, Adobe DNG, Fujifilm.</summary>
    private static readonly string[] RawExtensions = ["cr2", "cr3", "nef", "arw", "dng", "raf"];

    private static readonly HashSet<string> Heif = new(HeifExtensions, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Raw = new(RawExtensions, StringComparer.OrdinalIgnoreCase);

    /// <summary>The extensions of both, without dot: the defaults add them to the images.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [.. HeifExtensions, .. RawExtensions];

    /// <param name="extension">With or without the leading dot.</param>
    public static bool IsHeif(string? extension) => Heif.Contains(Bare(extension));

    /// <param name="extension">With or without the leading dot.</param>
    public static bool IsRaw(string? extension) => Raw.Contains(Bare(extension));

    /// <summary>The browser is shown a picture SFE makes, never the file itself.</summary>
    public static bool IsConverted(string? extension) => IsHeif(extension) || IsRaw(extension);

    private static string Bare(string? extension) => (extension ?? string.Empty).TrimStart('.');
}
