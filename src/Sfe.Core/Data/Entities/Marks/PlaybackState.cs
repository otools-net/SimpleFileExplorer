namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// How far one account played an indexed video or audio file, or read a PDF or an EPUB book
/// (agents/docs/features/watched-and-resume.md): where it stopped, and whether it played or read it to the end. Each
/// account has its own; the row goes with the file's index row and follows it through moves. Its own table, not a
/// column of <see cref="FileMark"/>: a mark's row is a favourite, and this one is written every few seconds while
/// something plays.
/// </summary>
public sealed class PlaybackState
{
    /// <summary>The file.</summary>
    public int FileId { get; set; }

    /// <summary>The file.</summary>
    public FileEntry? File { get; set; }

    /// <summary>The account (an id of the accounts' database, which lives elsewhere: no foreign key).</summary>
    public int UserId { get; set; }

    /// <summary>The most characters a <see cref="Place"/> may have.</summary>
    public const int MaxPlaceLength = 512;

    /// <summary>
    /// Where it stopped: seconds from the start of a video or audio file, the page of a PDF, the percentage read of a
    /// book.
    /// </summary>
    public double Position { get; set; }

    /// <summary>
    /// The length the player gave, in seconds; a PDF's pages; 100 for a book. Null when it didn't know it.
    /// </summary>
    public double? Duration { get; set; }

    /// <summary>
    /// The exact place in a book (its EPUB CFI, the book's own address of a spot in its text), whatever its layout or
    /// text size; null for other files.
    /// </summary>
    public string? Place { get; set; }

    /// <summary>Played to its end, or marked as watched: it stays so until marked as unwatched.</summary>
    public bool Finished { get; set; }

    /// <summary>When it was last written (UTC).</summary>
    public DateTime UpdatedAt { get; set; }
}
