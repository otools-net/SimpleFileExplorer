using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>Where the player is in a file of the library, or the reader in a PDF or a book.</summary>
/// <param name="Path">The file, relative to the library root.</param>
/// <param name="Position">Where it is, in seconds from the start (0 or more); a PDF's page; the percentage read of an
/// EPUB book.</param>
/// <param name="Duration">The file's length in seconds, when the player knows it, else the index's is used; a PDF's
/// pages; 100 for a book.</param>
/// <param name="Ended">True when it played the file to its end, or reached the last page.</param>
/// <param name="Place">A book's exact place, its EPUB CFI (512 characters at most); left out for other files.</param>
public sealed record PlaybackInput(
    string? Path,
    double? Position,
    double? Duration = null,
    bool? Ended = null,
    string? Place = null
);

/// <summary>Marks files as watched, or as not watched (a selection).</summary>
/// <param name="Paths">The files, relative to the library root.</param>
/// <param name="Watched">True marks them as watched; false forgets how far they were played.</param>
public sealed record WatchedInput(IReadOnlyList<string>? Paths, bool? Watched = null);

/// <summary>The files the account started and didn't finish, the latest first.</summary>
/// <param name="Items">The files, each with its <c>playback</c>.</param>
public sealed record ContinueListing(IReadOnlyList<LibraryItem> Items);
