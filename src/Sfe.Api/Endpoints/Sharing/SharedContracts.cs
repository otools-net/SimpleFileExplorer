using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What a guest sends to open a public share: the token of its link, and its password when it has one.
/// </summary>
public sealed record SharedOpenInput
{
    /// <summary>The token after <c>share#</c> in the link (43 characters).</summary>
    public string? Token { get; init; }

    /// <summary>The share's password; null or empty when it has none, or to learn whether it needs one.</summary>
    public string? Password { get; init; }
}

/// <summary>
/// The answer to opening a share: the share, with a pass for its routes (a cookie); or only that it needs a password.
/// </summary>
/// <param name="NeedsPassword">The share has a password and none was sent: nothing else is told.</param>
/// <param name="Share">The share opened; null when it needs a password.</param>
public sealed record SharedOpened(bool NeedsPassword, SharedSummary? Share);

/// <summary>A public share as its guests see it.</summary>
public sealed record SharedSummary
{
    /// <summary>The share's id: its routes are <c>shared/{id}/…</c>.</summary>
    public required long Id { get; init; }

    /// <summary>
    /// The title its owner gave it, else the name of its file, folder or collection; "Shared files" for items.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>A file, a folder, items, a folder that receives files, or a collection.</summary>
    public required PublicShareKind Kind { get; init; }

    /// <summary>Guests may download its files (one by one or as a zip).</summary>
    public bool AllowDownload { get; init; }

    /// <summary>Guests may open the sub-folders.</summary>
    public bool ShowSubfolders { get; init; }

    /// <summary>The downloads left before the limit; null when there is no limit.</summary>
    public int? DownloadsLeft { get; init; }

    /// <summary>When the link stops working (UTC); null when it doesn't expire.</summary>
    public DateTime? Expires { get; init; }

    /// <summary>
    /// How many items a share of items gives, or how many files a collection gives now; 0 for a file or a folder.
    /// </summary>
    public int ItemCount { get; init; }

    /// <summary>The file of a share of one file; null otherwise.</summary>
    public SharedItem? File { get; init; }

    /// <summary>
    /// A drop link (guests only send files): the largest file it takes, in bytes; null for other links, and when only
    /// the link's total limits a file.
    /// </summary>
    public long? MaxFileBytes { get; init; }
}

/// <summary>A file or folder of a public share.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Path">How the share's routes name it: from the shared folder, or from an item's position.</param>
/// <param name="Kind">A folder, or the kind of file.</param>
/// <param name="Extension">The file's extension, lower case without the dot; null for a folder or none.</param>
/// <param name="Size">The file's size in bytes; null for a folder.</param>
/// <param name="Modified">When it was last changed.</param>
public sealed record SharedItem(
    string Name,
    string Path,
    ItemKind Kind,
    string? Extension,
    long? Size,
    DateTimeOffset? Modified
);

/// <summary>A page of a shared folder, or of the items of a share, or of the files of a collection.</summary>
/// <param name="Items">The page's files and folders, folders first (a collection: its files in its order).</param>
/// <param name="Total">How many there are in all.</param>
/// <param name="Next">The <c>from</c> of the next page; null on the last one (and for a collection).</param>
/// <param name="After">A collection: the <c>after</c> of the next page; null on the last one, and for other
/// links.</param>
public sealed record SharedItemPage(IReadOnlyList<SharedItem> Items, int Total, int? Next, string? After = null);
