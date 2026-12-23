namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// Where a player is in a file of the library, as it reports it while it plays and when it stops; or a reader in a
/// document (<see cref="PlaybackRules.IsDocument"/>).
/// </summary>
/// <param name="Path">The file, relative to the library.</param>
/// <param name="Position">Where it is, in seconds from the start; a PDF's page; the percentage read of a book.</param>
/// <param name="Duration">The file's length in seconds, when the player knows it; a PDF's pages; 100 for a
/// book.</param>
/// <param name="Ended">It played the file to its end, or reached the last page.</param>
/// <param name="Place">A book's exact place (its EPUB CFI); null for other files.</param>
public sealed record PlaybackReport(
    string Path,
    double Position,
    double? Duration = null,
    bool Ended = false,
    string? Place = null
);

/// <summary>Marks files of the library as watched (played to the end) or not, for one account.</summary>
/// <param name="Paths">The files, relative to the library.</param>
/// <param name="Watched">True marks them as watched; false forgets how far they were played.</param>
public sealed record WatchedChange(IReadOnlyList<string> Paths, bool Watched);

/// <summary>How far an account played or read a file, after a report or a change.</summary>
/// <param name="Path">The file, relative to the library.</param>
/// <param name="Position">Where it stopped, in seconds (a PDF's page, a book's percentage); 0 when never played or
/// marked as watched.</param>
/// <param name="Duration">Its length in seconds (a PDF's pages, 100 for a book), when known.</param>
/// <param name="Finished">Played or read to the end, or marked as watched or read.</param>
/// <param name="Place">A book's exact place (its EPUB CFI); null for other files.</param>
public sealed record PlaybackView(string Path, double Position, double? Duration, bool Finished, string? Place = null);

/// <summary>
/// How far the asking account played or read a listed file (<c>playback</c> on listings and searches).
/// </summary>
/// <param name="Position">Where it stopped, in seconds (a PDF's page, a book's percentage).</param>
/// <param name="Duration">Its length in seconds (a PDF's pages, 100 for a book), when known.</param>
/// <param name="Finished">Played or read to the end, or marked as watched or read.</param>
/// <param name="Place">A book's exact place (its EPUB CFI); null for other files.</param>
public sealed record PlaybackSummary(double Position, double? Duration, bool Finished, string? Place = null);
