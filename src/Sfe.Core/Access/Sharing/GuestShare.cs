using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// A public share as its guests' routes read it (agents/docs/features/public-shares.md, §3): the row without its
/// owner's copy of the secret, and its items in order. Kept in memory a few seconds by
/// <see cref="PublicShareGuests"/>.
/// </summary>
public sealed record GuestShare
{
    /// <inheritdoc cref="PublicShare.Id"/>
    public required long Id { get; init; }

    /// <inheritdoc cref="PublicShare.TenantId"/>
    public required int TenantId { get; init; }

    /// <inheritdoc cref="PublicShare.UserId"/>
    public required int UserId { get; init; }

    /// <inheritdoc cref="PublicShare.Kind"/>
    public required PublicShareKind Kind { get; init; }

    /// <inheritdoc cref="PublicShare.Path"/>
    public string? Path { get; init; }

    /// <inheritdoc cref="PublicShare.CollectionId"/>
    public int? CollectionId { get; init; }

    /// <inheritdoc cref="PublicShare.Label"/>
    public string? Label { get; init; }

    /// <inheritdoc cref="PublicShare.Lookup"/>
    public required string Lookup { get; init; }

    /// <inheritdoc cref="PublicShare.PasswordHash"/>
    public string? PasswordHash { get; init; }

    /// <inheritdoc cref="PublicShare.PassStamp"/>
    public int PassStamp { get; init; }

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

    /// <inheritdoc cref="PublicShare.Expires"/>
    public DateTime? Expires { get; init; }

    /// <inheritdoc cref="PublicShare.Ended"/>
    public DateTime? Ended { get; init; }

    /// <summary>The items of a share of <see cref="PublicShareKind.Items"/>, by position; empty otherwise.</summary>
    public IReadOnlyList<GuestShareItem> Items { get; init; } = [];

    /// <summary>Neither ended nor expired at <paramref name="now"/> (UTC).</summary>
    public bool IsOpenAt(DateTime now) => Ended is null && (Expires is null || Expires > now);

    /// <summary>A drop link: guests only send files into its folder, and see nothing of it.</summary>
    public bool IsDrop => Kind == PublicShareKind.Drop;

    /// <summary>A link to a collection: its files are read from the collection at each request.</summary>
    public bool IsCollection => Kind == PublicShareKind.Collection;

    /// <summary>Its download limit is reached (as far as this copy knows).</summary>
    public bool LimitReached => DownloadLimit is { } limit && DownloadCount >= limit;
}

/// <summary>One item of a share of items: its position (its name in the guests' paths) and its root-relative path.</summary>
public sealed record GuestShareItem(int Position, string Path);
