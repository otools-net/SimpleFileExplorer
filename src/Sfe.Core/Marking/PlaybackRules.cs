using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// When a file counts as watched or read, and how often a report is written
/// (agents/docs/features/watched-and-resume.md).
/// </summary>
public static class PlaybackRules
{
    /// <summary>A file stopped this close to its end (in seconds) counts as watched: the credits of a film.</summary>
    public const double EndSeconds = 30;

    /// <summary>A file stopped within this share of its length from the end counts as watched too.</summary>
    public const double EndShare = 0.05;

    /// <summary>
    /// Reports of one file by one account closer together than this are not written (the player reports about every
    /// 15 seconds, and when it pauses or is left): unless they change whether it is finished.
    /// </summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Stopped near its end: within <see cref="EndSeconds"/> or <see cref="EndShare"/> of it, whichever is longer,
    /// and past its middle (a 20-second clip isn't watched at its start). Never without a length.
    /// </summary>
    public static bool IsFinished(double position, double? duration)
    {
        if (duration is not { } length || length <= 0)
            return false;
        var nearEnd = length - position <= Math.Max(EndSeconds, length * EndShare);
        return nearEnd && position >= length / 2;
    }

    /// <summary>The <see cref="PlaybackState.Duration"/> of a book: its position is the percentage read.</summary>
    public const double BookLength = 100;

    /// <summary>
    /// A document whose reading is kept on the same rows (the extension, with or without its dot): a PDF or a comic
    /// book, whose position is its page and length its pages, or an EPUB book, whose position is the percentage read
    /// and its place a CFI.
    /// </summary>
    public static bool IsDocument(string? extension) =>
        IsPdf(extension) || IsBook(extension) || Pictures.Comics.ComicFormats.IsComic(extension);

    /// <summary>A PDF (the extension, with or without its dot).</summary>
    public static bool IsPdf(string? extension) => Is(extension, "pdf");

    /// <summary>An EPUB book (the extension, with or without its dot).</summary>
    public static bool IsBook(string? extension) => Is(extension, "epub");

    /// <summary>A document is read once its last page (or the end of its last section) is reached.</summary>
    public static bool IsRead(double position, double? length) => length is > 0 && position >= length;

    private static bool Is(string? extension, string wanted) =>
        extension is not null && extension.TrimStart('.').Equals(wanted, StringComparison.OrdinalIgnoreCase);
}
