using Microsoft.AspNetCore.Mvc;
using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <param name="Kind"><c>folder</c>, <c>file</c>, <c>link</c> (never created when extracting) or <c>other</c>.</param>
/// <param name="Id">Its id in the archive's listing.</param>
/// <param name="Name">Its name.</param>
/// <param name="Size">Bytes once extracted (a folder: of its whole tree).</param>
/// <param name="Packed">0 when the format doesn't tell it per entry (a solid 7z or rar).</param>
/// <param name="Modified">Its modified time as stored; null when the archive has none.</param>
/// <param name="Encrypted">Its data needs the password.</param>
/// <param name="Folders">A folder's folders and entries right inside it, and its files in all.</param>
/// <param name="Files">A folder's entries right inside it.</param>
/// <param name="AllFiles">A folder's files in its whole tree.</param>
/// <param name="Where">In search results: the path of the folder it is in, its last folders after "…/" when
/// deep.</param>
/// <param name="Media">A file the library calls a picture, video or audio (<c>image</c>, <c>video</c>, <c>audio</c>:
/// <c>Sfe:FileTypes</c>), else null.</param>
/// <param name="In">In search results: the id of the folder it is in (to open it).</param>
public sealed record ArchiveItem(
    string Kind,
    long Id,
    string Name,
    long Size,
    long Packed,
    DateTime? Modified,
    bool Encrypted,
    long? Folders = null,
    long? Files = null,
    long? AllFiles = null,
    string? Where = null,
    string? Media = null,
    long? In = null
);

/// <param name="Items">Folders, then files, whose name holds the text; <c>Where</c> is the path of the folder each is
/// in.</param>
/// <param name="Next">Where to go on (a page cut short by its time has fewer items); null once all was looked
/// through.</param>
public sealed record ArchiveSearch(IReadOnlyList<ArchiveItem> Items, string? Next);

/// <summary>A folder on the way to the one listed.</summary>
/// <param name="Id">Its id in the archive's listing.</param>
/// <param name="Name">Its name.</param>
public sealed record ArchiveCrumb(long Id, string Name);

/// <param name="Skipped">Folders between the root and <paramref name="Last"/> (deep trees: the way is shown
/// collapsed).</param>
/// <param name="Last">The last folders of the way, down to the folder listed.</param>
public sealed record ArchiveTrail(int Skipped, IReadOnlyList<ArchiveCrumb> Last);

/// <param name="Format">The archive's format (<c>zip</c>, <c>7z</c>…).</param>
/// <param name="Complete">False when the list stopped (a limit, damage): <paramref name="Stopped"/> says why.</param>
/// <param name="Stopped">Why the list stopped, for the person; null when it is whole.</param>
/// <param name="NeedsPassword">The archive's list is encrypted and no unlock was given (or it expired): ask for
/// it.</param>
/// <param name="Entries">Entries in the list.</param>
/// <param name="LeftOut">Entries left out of the list (names that can't be shown safely, past a limit).</param>
/// <param name="Folder">The folder listed: its totals (<c>AllFiles</c>, <c>Size</c>: its whole tree).</param>
/// <param name="Trail">The way from the archive's top to the folder.</param>
/// <param name="Items">The page: folders, then files.</param>
/// <param name="Next">The cursor of the next page; null on the last one.</param>
/// <param name="Protected">Some of its files are encrypted: opening them needs the password.</param>
/// <param name="Unlocked">The unlock given opens this archive (its list was read with the password, or its files
/// open).</param>
/// <param name="Path">The folder's whole path in the archive ("" at its top): on a first page, for a folder at most
/// <see cref="ExploreEndpoints.MaxPathDepth"/> deep (links between its files are resolved from it); else null.</param>
public sealed record ArchiveListing(
    string Format,
    bool Complete,
    string? Stopped,
    bool NeedsPassword,
    long Entries,
    long LeftOut,
    ArchiveItem Folder,
    ArchiveTrail Trail,
    IReadOnlyList<ArchiveItem> Items,
    string? Next,
    bool Protected = false,
    bool Unlocked = false,
    string? Path = null
);

/// <summary>A password for an archive.</summary>
/// <param name="Path">The archive's path in the library.</param>
/// <param name="Password">The password, checked against the archive before an unlock is given.</param>
public sealed record ArchiveUnlockRequest(string? Path, string? Password);

/// <param name="Unlock">Sent back with later requests about this archive (header <c>X-SFE-Archive-Unlock</c>, or
/// <c>unlock</c> in an entry's address); 15 minutes unused, a sign-out or a change of the archive end it.</param>
public sealed record ArchiveUnlocked(string Unlock);

/// <param name="Read">Entries read so far.</param>
public sealed record ArchiveReading(long Read);

/// <param name="Archive">The archive's path in the library.</param>
/// <param name="Target">The folder to extract into.</param>
/// <param name="NewFolder">Into a new folder named after the archive (or after its one top folder); else straight into
/// <paramref name="Target"/>.</param>
/// <param name="Folders">Folders of the archive to extract (ids of its listing), with what they hold; none with
/// <paramref name="Files"/>: all of it.</param>
/// <param name="Files">Files of the archive to extract (ids of its listing).</param>
/// <param name="Conflicts">What to do with an item whose name is taken in the target.</param>
/// <param name="Unlock">The unlock of the archive (from <c>explore/unlock</c>), or its
/// <paramref name="Password"/>.</param>
/// <param name="Password">The archive's password, when no unlock is given.</param>
public sealed record ExtractRequest(
    string? Archive,
    string? Target,
    bool NewFolder = true,
    IReadOnlyList<long>? Folders = null,
    IReadOnlyList<long>? Files = null,
    ConflictChoice Conflicts = ConflictChoice.Ask,
    string? Unlock = null,
    string? Password = null
);

/// <summary>A page of a folder of an archive (<c>GET api/files/explore</c>).</summary>
public sealed record ArchiveListQuery(
    [FromQuery(Name = "path")] string? Path,
    [FromQuery(Name = "folder")] long? Folder,
    [FromQuery(Name = "at")] string? At,
    [FromQuery(Name = "after")] string? After,
    [FromQuery(Name = "limit")] int? Limit,
    [FromHeader(Name = ExploreEndpoints.UnlockHeader)] string? Unlock
);

/// <summary>A search in an archive (<c>GET api/files/explore/search</c>).</summary>
public sealed record ArchiveSearchQuery(
    [FromQuery(Name = "path")] string? Path,
    [FromQuery(Name = "q")] string? Q,
    [FromQuery(Name = "folder")] long? Folder,
    [FromQuery(Name = "after")] string? After,
    [FromQuery(Name = "limit")] int? Limit,
    [FromHeader(Name = ExploreEndpoints.UnlockHeader)] string? Unlock
);

/// <summary>
/// How a file of an archive is served (<c>GET api/files/explore/entry/…</c>): as a download, and with which unlock (a
/// query value, for the links of a document).
/// </summary>
public sealed record ArchiveEntryQuery(
    [FromQuery(Name = "download")] bool? Download,
    [FromQuery(Name = "unlock")] string? Unlock
);

/// <summary>A text file of an archive (<c>GET api/files/explore/text</c>).</summary>
public sealed record ArchiveTextQuery(
    [FromQuery(Name = "path")] string? Path,
    [FromQuery(Name = "id")] long? Id,
    [FromQuery(Name = "at")] string? At,
    [FromQuery(Name = "encoding")] string? Encoding,
    [FromHeader(Name = ExploreEndpoints.UnlockHeader)] string? Unlock
);

/// <param name="Id">Its id in the archive's listing (the page's address names it).</param>
/// <param name="Name">Its file name.</param>
/// <param name="Path">Its path in the archive (folders separated by <c>/</c>).</param>
/// <param name="Size">Bytes once extracted.</param>
public sealed record ComicPage(long Id, string Name, string Path, long Size);

/// <param name="Pages">The pictures of the archive, in reading order.</param>
/// <param name="Complete">False when not every page may be there: the archive's list stopped, or a bound of the
/// route cut it.</param>
/// <param name="NeedsPassword">The archive's list is encrypted: its pages can't be listed.</param>
/// <param name="Encrypted">Pictures left out because their data is encrypted.</param>
public sealed record ComicPages(IReadOnlyList<ComicPage> Pages, bool Complete, bool NeedsPassword, int Encrypted);
