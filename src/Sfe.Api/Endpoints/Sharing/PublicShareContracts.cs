namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// A public share to make: give exactly one of <see cref="Path"/> (a file or a folder), <see cref="Paths"/> (chosen
/// items), <see cref="Query"/> (the results of a search now, kept as items) or <see cref="Collection"/>.
/// </summary>
public sealed record PublicShareInput
{
    /// <summary>A file or folder of the library, relative to its root; not the root itself.</summary>
    public string? Path { get; init; }

    /// <summary>Files and folders of the library, relative to its root, in the order guests see them.</summary>
    public IReadOnlyList<string>? Paths { get; init; }

    /// <summary>
    /// A search, in the library's query language: the files it finds now (that the account may share) become the
    /// items; files found later are not added.
    /// </summary>
    public string? Query { get; init; }

    /// <summary>
    /// One of the account's own collections, by id: guests see its files in its order, as they are at each visit (files
    /// added later appear, files taken out disappear). Only the collection's owner may share it.
    /// </summary>
    public int? Collection { get; init; }

    /// <summary>The folder <see cref="Query"/> searches, with everything below it; empty or null: all.</summary>
    public string? Folder { get; init; }

    /// <summary>The title guests see; the target's name when empty.</summary>
    public string? Label { get; init; }

    /// <summary>When the link stops working (UTC); null: never, unless the space sets a longest life.</summary>
    public DateTime? Expires { get; init; }

    /// <summary>The password guests type (8 characters or more, not a common one); null or empty: none.</summary>
    public string? Password { get; init; }

    /// <summary>Guests may download the files; otherwise they only view them.</summary>
    public bool AllowDownload { get; init; } = true;

    /// <summary>Guests of a folder may open its sub-folders.</summary>
    public bool ShowSubfolders { get; init; } = true;

    /// <summary>The downloads allowed (1 or more); null: no limit.</summary>
    public int? DownloadLimit { get; init; }

    /// <summary>
    /// A folder that guests only send files into: they see nothing of what it holds, and the downloads, sub-folders
    /// and download limit are ignored. The account also needs `files.upload` at the folder.
    /// </summary>
    public bool UploadOnly { get; init; }

    /// <summary>
    /// With <see cref="UploadOnly"/>: the most guests may send in all, in bytes (files being sent counted at their full
    /// size); null: 1 GB, or the space's maximum when it is smaller.
    /// </summary>
    public long? DropLimit { get; init; }

    /// <summary>
    /// With <see cref="UploadOnly"/>: the largest file a guest may send, in bytes; null: no limit but the total.
    /// </summary>
    public long? DropFileLimit { get; init; }
}

/// <summary>What to change of a public share; a value left out (or null) stays as it is.</summary>
public sealed record PublicShareUpdate
{
    /// <summary>The title guests see; empty: the target's name.</summary>
    public string? Label { get; init; }

    /// <summary>A new end (UTC).</summary>
    public DateTime? Expires { get; init; }

    /// <summary>True: the link never expires (unless the space sets a longest life).</summary>
    public bool NoExpiry { get; init; }

    /// <summary>A new password; guests who opened the link type it again.</summary>
    public string? Password { get; init; }

    /// <summary>True: the link needs no password any more.</summary>
    public bool RemovePassword { get; init; }

    /// <summary>Guests may download the files.</summary>
    public bool? AllowDownload { get; init; }

    /// <summary>Guests of a folder may open its sub-folders.</summary>
    public bool? ShowSubfolders { get; init; }

    /// <summary>A new download limit (1 or more).</summary>
    public int? DownloadLimit { get; init; }

    /// <summary>True: no download limit any more.</summary>
    public bool NoDownloadLimit { get; init; }

    /// <summary>A link that receives files: the new most guests may send in all, in bytes.</summary>
    public long? DropLimit { get; init; }

    /// <summary>A link that receives files: the new largest file, in bytes.</summary>
    public long? DropFileLimit { get; init; }

    /// <summary>True: a link that receives files has no largest file any more (only its total).</summary>
    public bool NoDropFileLimit { get; init; }

    /// <summary>True: the share gets a new link; the old link stops working, the options and counts stay.</summary>
    public bool NewAddress { get; init; }
}
