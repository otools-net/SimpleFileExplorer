namespace Otools.Net.Sfe.Core.Pictures.Comics;

/// <summary>
/// Comic books (agents/docs/features/comic-reader.md): archives of pictures, one per page, named so that their
/// order is the reading order. SFE reads them as it explores archives: CBZ (zip), CB7 (7z), CBR (rar), CBT (tar).
/// </summary>
public static class ComicFormats
{
    private static readonly HashSet<string> Comics = new(
        ["cbz", "cb7", "cbr", "cbt"],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>The pictures a page may be: those every browser shows.</summary>
    private static readonly HashSet<string> Pages = new(
        ["jpg", "jpeg", "png", "gif", "webp", "avif", "bmp"],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>A comic book, by its extension (with or without the leading dot).</summary>
    public static bool IsComic(string? extension) => Comics.Contains(Bare(extension));

    /// <summary>A file of a comic (or of a folder read as one) that is a page: a picture, by its name.</summary>
    public static bool IsPage(string? name) => Pages.Contains(Bare(Path.GetExtension(name)));

    private static string Bare(string? extension) => (extension ?? string.Empty).TrimStart('.');
}
