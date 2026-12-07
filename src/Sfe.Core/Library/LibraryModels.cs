using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>What an entry of a listing is, as its extension classifies it (<see cref="MediaClassifier"/>).
/// </summary>
public enum ItemKind
{
    /// <summary>A folder.</summary>
    Directory,

    /// <summary>A file of an image extension.</summary>
    Image,

    /// <summary>A file of a video extension.</summary>
    Video,

    /// <summary>A file of an audio extension.</summary>
    Audio,

    /// <summary>Any other file.</summary>
    File,
}

/// <summary>What a listing or a search is sorted by; folders come first when browsing.</summary>
public enum SortField
{
    /// <summary>Name, in natural order (<see cref="NaturalComparer"/>).</summary>
    Name,

    /// <summary>Last modification time.</summary>
    Modified,

    /// <summary>Size in bytes.</summary>
    Size,

    /// <summary>Extension.</summary>
    Type,

    /// <summary>Full path, grouping search results by folder; the same as <see cref="Name"/> when browsing.</summary>
    Path,

    /// <summary>
    /// Length of videos and audio, from the index: searches only; the same as <see cref="Name"/> when browsing.
    /// </summary>
    Duration,

    /// <summary>
    /// Width × height of images and videos, from the index: searches only; the same as <see cref="Name"/> when
    /// browsing.
    /// </summary>
    Resolution,

    /// <summary>
    /// The stars of the space's rating, from the index: searches only; the same as <see cref="Name"/> when browsing.
    /// </summary>
    Rating,

    /// <summary>
    /// When pictures and videos were taken (<see cref="Data.FileEntry.TakenAt"/>), from the index: searches only;
    /// the same as <see cref="Name"/> when browsing.
    /// </summary>
    Taken,

    /// <summary>
    /// The artist of audio files (<see cref="Data.FileEntry.Artist"/>), from the index: searches only; the same as
    /// <see cref="Name"/> when browsing.
    /// </summary>
    Artist,
}

/// <summary>A file or folder of a listing or of search results.</summary>
/// <param name="Name">Its name, extension included.</param>
/// <param name="Path">Path relative to the library root, '/' separated.</param>
/// <param name="Kind">Folder, or the kind of file its extension says.</param>
/// <param name="Extension">The extension in lower case, without its dot; null for folders and files without
/// one.</param>
/// <param name="Size">Size in bytes; null for folders.</param>
/// <param name="Modified">Last modification time (UTC).</param>
/// <param name="Directory">Parent folder (relative), only filled for search results.</param>
/// <param name="Tags">Tags set on a file (not inherited ones); null for folders, or when the index is
/// unavailable.</param>
/// <param name="Width">Pixel width of an image or video, when the index knows it (see
/// <see cref="Data.FileEntry.Width"/>).</param>
/// <param name="Height">Pixel height, set along with <paramref name="Width"/>.</param>
/// <param name="Duration">Seconds of a video or audio file, when the index knows them (see
/// <see cref="Data.FileEntry.Duration"/>).</param>
/// <param name="Indexed">
/// Browsing only: whether the index has this file or folder (false until a scan reaches it); null when the index could
/// not be read, and for search results, which all come from the index.
/// </param>
/// <param name="IndexedItems">
/// Browsing only, for an indexed folder: how many files and sub-folders directly inside it the index has.
/// </param>
/// <param name="Excluded">
/// Browsing only, for a folder kept out of scans, trickplay or thumbnails (<see cref="FolderExclusions"/>): through
/// which listed folder; null when it is in none.
/// </param>
/// <param name="DefaultTags">
/// Browsing only, for a folder: the default tags set on it (<see cref="FolderDefaultTags"/>, not the inherited ones);
/// null when it has none.
/// </param>
/// <param name="ReadOnly">
/// Browsing only, for a file: true when the disk marks it read-only (the attribute on Windows; elsewhere the mode bits
/// leave the server's account no write), so it can't be saved over; null otherwise.
/// </param>
/// <param name="Favourite">
/// For a file of the library, when the signed-in account may mark files: true when it is one of its favourites; null
/// otherwise (agents/docs/features/favourites-and-ratings.md).
/// </param>
/// <param name="Rating">
/// For an indexed file of the library, its stars (1 to 5), the same for everyone in the space; null when it has none.
/// </param>
/// <param name="TakenAt">
/// For an indexed picture or video of the library, when it was taken, on the camera's clock and without a time zone
/// (<see cref="Data.FileEntry.TakenAt"/>); null when not known.
/// </param>
/// <param name="Playback">
/// For a file of the library the signed-in account played (and may keep that for): where it stopped and whether it
/// finished it; null otherwise (agents/docs/features/watched-and-resume.md).
/// </param>
/// <param name="Music">
/// For an indexed audio file of the library, what its tags say (artist, album, title…); null when they weren't read
/// yet or say nothing (agents/docs/features/music-tags.md).
/// </param>
/// <param name="Described">
/// True when a file of the library has a description (agents/docs/features/descriptions.md); null otherwise.
/// </param>
public sealed record LibraryItem(
    string Name,
    string Path,
    ItemKind Kind,
    string? Extension,
    long? Size,
    DateTimeOffset? Modified,
    string? Directory = null,
    IReadOnlyList<TagSummary>? Tags = null,
    int? Width = null,
    int? Height = null,
    double? Duration = null,
    bool? Indexed = null,
    int? IndexedItems = null,
    FolderExclusionState? Excluded = null,
    IReadOnlyList<TagSummary>? DefaultTags = null,
    bool? ReadOnly = null,
    bool? Favourite = null,
    int? Rating = null,
    DateTime? TakenAt = null,
    Marking.PlaybackSummary? Playback = null,
    Indexing.Music.MusicTags? Music = null,
    bool? Described = null
);

/// <summary>A step of the way from the library root to a folder.</summary>
/// <param name="Name">The folder's name; the library's name for the root.</param>
/// <param name="Path">The folder, relative to the library root; empty for the root.</param>
public sealed record Breadcrumb(string Name, string Path);

/// <summary>A page of a folder's entries.</summary>
/// <param name="Path">The folder, relative to the library root; empty for the root.</param>
/// <param name="Name">Its name.</param>
/// <param name="ParentPath">Its parent folder; null for the root.</param>
/// <param name="Breadcrumbs">The way from the root to it.</param>
/// <param name="Items">The entries of the page, folders first.</param>
/// <param name="Offset">How many entries come before the page.</param>
/// <param name="Limit">How many entries a page holds at most.</param>
/// <param name="Total">How many entries the folder has (those folder rules show).</param>
/// <param name="DirectoryCount">How many of them are folders.</param>
/// <param name="FileCount">How many of them are files.</param>
/// <param name="Access">What folder rules let the asker do here; null when none apply to it (every right of the
/// space).</param>
/// <param name="Exclusions">What the folder is kept out of (scans, trickplay, thumbnails); null when nothing.</param>
/// <param name="DefaultTags">The default tags of the folder, its own and its parents'; null when none.</param>
/// <param name="ReadOnly">Why the asker can't change the folder's files (SFE's reasons first, then the disk's);
/// null when it can.</param>
/// <param name="FolderOrder">The order the asker keeps for this folder (agents/docs/features/folder-order.md); null
/// when it keeps none. The folder is listed in it when the request asks (<c>folderOrder=true</c>).</param>
public sealed record DirectoryListing(
    string Path,
    string Name,
    string? ParentPath,
    IReadOnlyList<Breadcrumb> Breadcrumbs,
    IReadOnlyList<LibraryItem> Items,
    int Offset,
    int Limit,
    int Total,
    int DirectoryCount,
    int FileCount,
    FolderAccessView? Access = null,
    FolderExclusionState? Exclusions = null,
    FolderDefaults? DefaultTags = null,
    ReadOnlyReason? ReadOnly = null,
    ListingOrder? FolderOrder = null
);

/// <summary>What folder rules let the asker do in a folder (agents/docs/features/folder-access.md).</summary>
/// <param name="Rights">The rights it has here.</param>
/// <param name="PathOnly">It doesn't see the folder: the folder only leads to what it sees below.</param>
/// <param name="Children">The entries whose access differs from the folder's, by name; the others have the
/// folder's.</param>
/// <param name="Start">Where the asker's library starts when not at the top: the folders above it only lead there,
/// one way (agents/docs/features/folder-access.md, "Start folder"). Null when it starts at the top, and on
/// children.</param>
/// <param name="ReadOnly">None of its rights changes files (agents/docs/features/item-access.md).</param>
public sealed record FolderAccessView(
    IReadOnlyList<string> Rights,
    bool PathOnly,
    IReadOnlyDictionary<string, FolderAccessView>? Children = null,
    string? Start = null,
    bool ReadOnly = false
);

/// <summary>The folders before and after a folder in its parent.</summary>
/// <param name="Path">The folder, relative to the library root.</param>
/// <param name="Previous">The folder listed before this one in its parent; null for the first one or the root.</param>
/// <param name="Next">The folder listed after this one; null for the last one or the root.</param>
/// <param name="Position">1-based place of the folder among its parent's folders; 0 when not listed there
/// (root).</param>
/// <param name="Count">Number of folders in the parent.</param>
public sealed record FolderSiblings(string Path, LibraryItem? Previous, LibraryItem? Next, int Position, int Count);

/// <summary>The pictures shown on a folder's card.</summary>
/// <param name="Path">The folder, relative to the library root.</param>
/// <param name="Items">Its first pictures (images, videos with thumbnails) in name order; empty when it has
/// none.</param>
public sealed record FolderCover(string Path, IReadOnlyList<LibraryItem> Items);

/// <summary>A page of search results.</summary>
/// <param name="Query">The search, as typed.</param>
/// <param name="Path">The folder searched in, relative to the library root; empty for the whole library.</param>
/// <param name="Items">The matches of the page.</param>
/// <param name="Limit">How many matches a page holds at most.</param>
/// <param name="HasMore">There are matches after this page.</param>
/// <param name="Next">Value of the <c>after</c> parameter that requests the next page; null on the last page.</param>
/// <param name="Total">
/// Number of matches, counted on the first page only (null on the next ones) and at most
/// <see cref="Search.FileSearchService.CountLimit"/>.
/// </param>
/// <param name="TotalCapped">The count stopped at the limit: there are more matches than
/// <paramref name="Total"/>.</param>
public sealed record SearchResults(
    string Query,
    string Path,
    IReadOnlyList<LibraryItem> Items,
    int Limit,
    bool HasMore,
    string? Next,
    int? Total = null,
    bool TotalCapped = false
);
