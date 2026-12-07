using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>A public share to make, its target checked by the route (the owner may share it, it exists).</summary>
public sealed record PublicShareDraft
{
    /// <summary>The space of the target.</summary>
    public required int TenantId { get; init; }

    /// <summary>The owner: guests see what this account may see.</summary>
    public required int UserId { get; init; }

    /// <summary>A file, a folder or items.</summary>
    public required PublicShareKind Kind { get; init; }

    /// <summary>The file or folder, root-relative; null for items.</summary>
    public string? Path { get; init; }

    /// <inheritdoc cref="PublicShare.CollectionId"/>
    public int? CollectionId { get; init; }

    /// <summary>The items, root-relative, in order; empty unless <see cref="Kind"/> is items.</summary>
    public IReadOnlyList<string> Items { get; init; } = [];

    /// <inheritdoc cref="PublicShare.Label"/>
    public string? Label { get; init; }

    /// <inheritdoc cref="PublicShare.Expires"/>
    public DateTime? Expires { get; init; }

    /// <summary>The password guests type; null or empty: none.</summary>
    public string? Password { get; init; }

    /// <inheritdoc cref="PublicShare.AllowDownload"/>
    public bool AllowDownload { get; init; }

    /// <inheritdoc cref="PublicShare.ShowSubfolders"/>
    public bool ShowSubfolders { get; init; }

    /// <inheritdoc cref="PublicShare.DownloadLimit"/>
    public int? DownloadLimit { get; init; }

    /// <inheritdoc cref="PublicShare.DropLimit"/>
    public long? DropLimit { get; init; }

    /// <inheritdoc cref="PublicShare.DropFileLimit"/>
    public long? DropFileLimit { get; init; }
}

/// <summary>What an owner changes of a share; a null value leaves it as it is.</summary>
public sealed record PublicShareChange
{
    /// <summary>The title guests see; empty: the target's name.</summary>
    public string? Label { get; init; }

    /// <summary>A new end (UTC).</summary>
    public DateTime? Expires { get; init; }

    /// <summary>The share never expires (any <see cref="Expires"/> is ignored).</summary>
    public bool NoExpiry { get; init; }

    /// <summary>A new password: guests who opened the share type it again.</summary>
    public string? Password { get; init; }

    /// <summary>The share needs no password any more (any <see cref="Password"/> is ignored).</summary>
    public bool RemovePassword { get; init; }

    /// <inheritdoc cref="PublicShare.AllowDownload"/>
    public bool? AllowDownload { get; init; }

    /// <inheritdoc cref="PublicShare.ShowSubfolders"/>
    public bool? ShowSubfolders { get; init; }

    /// <summary>A new download limit.</summary>
    public int? DownloadLimit { get; init; }

    /// <summary>No download limit any more (any <see cref="DownloadLimit"/> is ignored).</summary>
    public bool NoDownloadLimit { get; init; }

    /// <summary>A drop link's new total, in bytes.</summary>
    public long? DropLimit { get; init; }

    /// <summary>A drop link's new largest file, in bytes.</summary>
    public long? DropFileLimit { get; init; }

    /// <summary>A drop link has no largest file any more (any <see cref="DropFileLimit"/> is ignored).</summary>
    public bool NoDropFileLimit { get; init; }

    /// <summary>A new link for the share: the old one stops, the options and counts stay.</summary>
    public bool NewAddress { get; init; }
}

/// <summary>Where a public share stands.</summary>
public enum PublicShareStatus
{
    /// <summary>Its link works (while the space allows shares and its owner may still share the target).</summary>
    Working,

    /// <summary>Its end date has passed.</summary>
    Expired,

    /// <summary>It was ended (<see cref="PublicShareInfo.EndReason"/> says why).</summary>
    Ended,
}

/// <summary>A public share as its owner and the space's administrators see it.</summary>
public sealed record PublicShareInfo
{
    /// <summary>The share's id, for the routes that change or end it.</summary>
    public required long Id { get; init; }

    /// <summary>The space of the target.</summary>
    public required int TenantId { get; init; }

    /// <summary>The owner's account.</summary>
    public required int UserId { get; init; }

    /// <summary>The owner's account name.</summary>
    public required string Owner { get; init; }

    /// <summary>A file, a folder or items.</summary>
    public required PublicShareKind Kind { get; init; }

    /// <summary>The file or folder, root-relative; null for items.</summary>
    public string? Path { get; init; }

    /// <inheritdoc cref="PublicShare.CollectionId"/>
    public int? CollectionId { get; init; }

    /// <summary>
    /// A link to a collection: the collection's name now; null for other links, and when the collection is gone or
    /// its space can't be read.
    /// </summary>
    public string? CollectionName { get; init; }

    /// <summary>How many items it gives (0 for a file or a folder).</summary>
    public int ItemCount { get; init; }

    /// <inheritdoc cref="PublicShare.Label"/>
    public string? Label { get; init; }

    /// <summary>Guests type a password.</summary>
    public bool HasPassword { get; init; }

    /// <inheritdoc cref="PublicShare.AllowDownload"/>
    public bool AllowDownload { get; init; }

    /// <inheritdoc cref="PublicShare.ShowSubfolders"/>
    public bool ShowSubfolders { get; init; }

    /// <inheritdoc cref="PublicShare.DownloadLimit"/>
    public int? DownloadLimit { get; init; }

    /// <inheritdoc cref="PublicShare.DownloadCount"/>
    public int DownloadCount { get; init; }

    /// <inheritdoc cref="PublicShare.DropLimit"/>
    public long? DropLimit { get; init; }

    /// <inheritdoc cref="PublicShare.DropFileLimit"/>
    public long? DropFileLimit { get; init; }

    /// <summary>A drop link: the bytes of the files guests sent.</summary>
    public long DroppedBytes { get; init; }

    /// <summary>A drop link: the files guests sent.</summary>
    public int DroppedFiles { get; init; }

    /// <inheritdoc cref="PublicShare.LastDropped"/>
    public DateTime? LastDropped { get; init; }

    /// <inheritdoc cref="PublicShare.OpenCount"/>
    public int OpenCount { get; init; }

    /// <inheritdoc cref="PublicShare.LastOpened"/>
    public DateTime? LastOpened { get; init; }

    /// <inheritdoc cref="PublicShare.Created"/>
    public DateTime Created { get; init; }

    /// <inheritdoc cref="PublicShare.Expires"/>
    public DateTime? Expires { get; init; }

    /// <inheritdoc cref="PublicShare.Ended"/>
    public DateTime? Ended { get; init; }

    /// <inheritdoc cref="PublicShare.EndReason"/>
    public PublicShareEndReason? EndReason { get; init; }

    /// <summary>Working, expired or ended.</summary>
    public PublicShareStatus Status { get; init; }

    /// <summary>
    /// The link, relative to the app's address (<c>share#&lt;token&gt;</c>), for its owner while it works; null for
    /// administrators, and when the server's keys changed (then the owner gives the share a new address).
    /// </summary>
    public string? Link { get; init; }
}

/// <summary>One page of public shares, newest first; <paramref name="Next"/> asks for the page after it.</summary>
public sealed record PublicSharePage(IReadOnlyList<PublicShareInfo> Shares, long? Next);

/// <summary>A public share with its items (those of a share of items, in order; empty otherwise).</summary>
public sealed record PublicShareDetail(PublicShareInfo Share, IReadOnlyList<string> Items);

/// <summary>A share made or changed, or why it couldn't be; null and null: no such share.</summary>
public sealed record PublicShareResult(PublicShareInfo? Share, string? Error)
{
    /// <summary>The values refused, with why.</summary>
    public static PublicShareResult Refused(string error) => new(null, error);
}
