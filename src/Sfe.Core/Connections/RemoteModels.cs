namespace Otools.Net.Sfe.Core.Connections;

/// <param name="Items">The page's items.</param>
/// <param name="Cursor">Asks for the next page; null on the last one.</param>
public sealed record RemotePage(IReadOnlyList<RemoteItem> Items, string? Cursor);

/// <summary>
/// Bytes <paramref name="From"/> to <paramref name="To"/> of a file, both included; no end = to its end.
/// </summary>
public sealed record RemoteRange(long From, long? To = null);

/// <summary>Where a finished upload goes.</summary>
/// <param name="Path">Where the file goes, relative to the connection's root.</param>
/// <param name="Length">The size of the whole file: the sum of the parts sent.</param>
/// <param name="Conflict">What to do when something of the same name is there.</param>
/// <param name="Modified">The file's date on the uploader's computer, kept when the provider takes one.</param>
public sealed record RemoteUploadTarget(
    string Path,
    long Length,
    RemoteConflict Conflict,
    DateTimeOffset? Modified = null
);

/// <summary>What to do when something of the same name is already at the destination.</summary>
public enum RemoteConflict
{
    /// <summary>Nothing is written: <see cref="RemoteErrorKind.Exists"/>.</summary>
    Fail,

    /// <summary>The new item gets a free name next to the other (the provider's own numbering).</summary>
    KeepBoth,

    /// <summary>A file takes the place of the file there; never of a folder.</summary>
    Replace,
}

/// <param name="Path">Where the item is now, or was (deleted); empty for a deletion told by <paramref name="Id"/>
/// alone.</param>
/// <param name="Item">The item as it is now; null when it was deleted (or left the connection's root folder).</param>
/// <param name="Id">A deleted item's provider id, from a provider that can't tell where it was (Google Drive tells
/// ids): the index finds it by its id.</param>
/// <param name="Unlisted">A folder whose items the changes don't bring (moved in from elsewhere, taken back from the
/// trash): listed after the changes when the index doesn't hold it.</param>
public sealed record RemoteChange(string Path, RemoteItem? Item, string? Id = null, bool Unlisted = false)
{
    /// <summary>An item gone (deleted, or out of the root folder), known by its provider id only.</summary>
    public static RemoteChange GoneById(string id) => new("", null, id);
}

/// <param name="Changes">The page's changes, in order.</param>
/// <param name="Cursor">To ask from next time.</param>
/// <param name="HasMore">More changes wait: ask again with <paramref name="Cursor"/>.</param>
/// <param name="Reset">The provider no longer knows the cursor given: everything must be listed again.</param>
public sealed record RemoteChanges(
    IReadOnlyList<RemoteChange> Changes,
    string Cursor,
    bool HasMore = false,
    bool Reset = false
);

/// <param name="Used">Bytes used.</param>
/// <param name="Total">Null when the storage has no limit it tells.</param>
public sealed record RemoteSpace(long Used, long? Total);
