using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// Shares as their owners and administrators see them (<see cref="PublicShareInfo"/>): read with their owner's name
/// and their item count, their link given back to the owner from the protected secret.
/// </summary>
public sealed class PublicShareViews(IPublicShareProtector protector, TimeProvider clock)
{
    /// <summary>What a link starts with, relative to the app's address; the token follows.</summary>
    public const string LinkStart = "share#";

    /// <summary>A share's row with its owner's name and its item count.</summary>
    internal sealed record Row(PublicShare Share, string Owner, int ItemCount);

    /// <summary>The rows of <paramref name="shares"/>, with their owners' names and item counts.</summary>
    internal static IQueryable<Row> Rows(AccessDbContext db, IQueryable<PublicShare> shares) =>
        from share in shares
        join user in db.Users on share.UserId equals user.Id
        select new Row(share, user.UserName, db.PublicShareItems.Count(i => i.ShareId == share.Id));

    /// <summary>The share as seen by its owner (<paramref name="withLink"/>) or by an administrator.</summary>
    internal PublicShareInfo Of(Row row, bool withLink)
    {
        var share = row.Share;
        var status = StatusOf(share);
        return new PublicShareInfo
        {
            Id = share.Id,
            TenantId = share.TenantId,
            UserId = share.UserId,
            Owner = row.Owner,
            Kind = share.Kind,
            Path = share.Path,
            CollectionId = share.CollectionId,
            ItemCount = row.ItemCount,
            Label = share.Label,
            HasPassword = share.PasswordHash is not null,
            AllowDownload = share.AllowDownload,
            ShowSubfolders = share.ShowSubfolders,
            DownloadLimit = share.DownloadLimit,
            DownloadCount = share.DownloadCount,
            DropLimit = share.DropLimit,
            DropFileLimit = share.DropFileLimit,
            DroppedBytes = share.DroppedBytes ?? 0,
            DroppedFiles = share.DroppedFiles ?? 0,
            LastDropped = share.LastDropped,
            OpenCount = share.OpenCount,
            LastOpened = share.LastOpened,
            Created = share.Created,
            Expires = share.Expires,
            Ended = share.Ended,
            EndReason = share.EndReason,
            Status = status,
            Link = withLink && status != PublicShareStatus.Ended ? LinkOf(share) : null,
        };
    }

    /// <summary>Working, expired or ended, now.</summary>
    private PublicShareStatus StatusOf(PublicShare share)
    {
        if (share.Ended is not null)
            return PublicShareStatus.Ended;
        return share.Expires is { } expires && expires <= clock.GetUtcNow().UtcDateTime
            ? PublicShareStatus.Expired
            : PublicShareStatus.Working;
    }

    /// <summary>The share's link from its protected secret; null when the server's keys can't read it.</summary>
    private string? LinkOf(PublicShare share) =>
        share.SecretProtected is { } kept && protector.Unprotect(kept) is { } secret
            ? LinkStart + PublicShareToken.Of(share.Lookup, secret)
            : null;
}
