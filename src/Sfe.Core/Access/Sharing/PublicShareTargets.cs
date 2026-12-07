using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// What happens to public shares when their targets change on the disk through SFE
/// (agents/docs/features/public-shares.md): a rename or a move takes their paths along, a delete or a missing target
/// ends them. Shares of <see cref="PublicShareKind.Items"/> lose only the items that went, and end with the last one.
/// Paths are root-relative and compared as the host's file system does; the database only narrows the rows read
/// (<c>LIKE</c> ignores case on every provider), so a rename reads the rows at or below it, never the whole space's.
/// </summary>
public sealed class PublicShareTargets(
    IDbContextFactory<AccessDbContext> dbFactory,
    AccessChanges changes,
    TimeProvider clock
)
{
    /// <summary>
    /// The shares and items at or below <paramref name="from"/> follow it to <paramref name="to"/> (a file or folder
    /// renamed or moved in the space; root-relative paths). Ended shares keep their paths.
    /// </summary>
    /// <returns>Paths changed.</returns>
    public async Task<int> MovePathsAsync(
        int tenantId,
        string from,
        string to,
        CancellationToken cancellationToken = default
    )
    {
        if (from.Length == 0)
            return 0;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var shares = await SharesAtOrBelowAsync(db, tenantId, from, cancellationToken);
        var items = await ItemsAtOrBelowAsync(db, tenantId, from, cancellationToken);
        foreach (var share in shares)
            share.Path = to + share.Path![from.Length..];
        foreach (var item in items)
            item.Path = to + item.Path[from.Length..];
        await db.SaveChangesAsync(cancellationToken);
        return Told(shares.Count + items.Count);
    }

    /// <summary>
    /// Ends the shares whose target is at or below <paramref name="gone"/> (root-relative), for
    /// <paramref name="reason"/>; the items there leave their shares, and a share left without items ends.
    /// </summary>
    /// <returns>Shares ended.</returns>
    public async Task<int> EndAtOrBelowAsync(
        int tenantId,
        string gone,
        PublicShareEndReason reason,
        CancellationToken cancellationToken = default
    )
    {
        if (gone.Length == 0)
            return 0;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.PublicShares.AnyAsync(s => s.TenantId == tenantId && s.Ended == null, cancellationToken))
            return 0;

        var now = clock.GetUtcNow().UtcDateTime;
        var ended = await SharesAtOrBelowAsync(db, tenantId, gone, cancellationToken);
        foreach (var share in ended)
            End(share, reason, now);

        var items = await ItemsAtOrBelowAsync(db, tenantId, gone, cancellationToken);
        db.PublicShareItems.RemoveRange(items);
        await db.SaveChangesAsync(cancellationToken);
        var emptied = await EndEmptiedAsync(db, items.Select(i => i.ShareId), reason, now, cancellationToken);
        Told(ended.Count + emptied + items.Count);
        return ended.Count + emptied;
    }

    /// <summary>
    /// Ends one share found without its target by a request (<see cref="PublicShareEndReason.Missing"/>): a file made
    /// later under the same name is never served by it. False when it had ended already.
    /// </summary>
    public async Task<bool> EndMissingAsync(long shareId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var ended = await db
            .PublicShares.Where(s => s.Id == shareId && s.Ended == null)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(x => x.Ended, now)
                        .SetProperty(x => x.EndReason, PublicShareEndReason.Missing)
                        .SetProperty(x => x.PassStamp, x => x.PassStamp + 1),
                cancellationToken
            );
        return Told(ended) > 0;
    }

    /// <summary>
    /// Ends the links to the collection <paramref name="collectionId"/> of the space still in force (a collection
    /// deleted, or found gone by a request), for <paramref name="reason"/>; answers how many. Another collection made
    /// later never takes them over.
    /// </summary>
    public async Task<int> EndCollectionAsync(
        int tenantId,
        int collectionId,
        PublicShareEndReason reason,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var ended = await db
            .PublicShares.Where(s =>
                s.TenantId == tenantId
                && s.CollectionId == collectionId
                && s.Kind == PublicShareKind.Collection
                && s.Ended == null
            )
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(x => x.Ended, now)
                        .SetProperty(x => x.EndReason, reason)
                        .SetProperty(x => x.PassStamp, x => x.PassStamp + 1),
                cancellationToken
            );
        return Told(ended);
    }

    /// <summary>Marks a share ended: its guests' passes stop at their next request.</summary>
    internal static void End(PublicShare share, PublicShareEndReason reason, DateTime now)
    {
        share.Ended = now;
        share.EndReason = reason;
        share.PassStamp++;
    }

    /// <summary>The shares of <paramref name="shareIds"/> left without an item ended; answers how many.</summary>
    private static async Task<int> EndEmptiedAsync(
        AccessDbContext db,
        IEnumerable<long> shareIds,
        PublicShareEndReason reason,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        var ids = shareIds.Distinct().ToList();
        if (ids.Count == 0)
            return 0;
        var emptied = await db
            .PublicShares.Where(s =>
                ids.Contains(s.Id) && s.Ended == null && !db.PublicShareItems.Any(i => i.ShareId == s.Id)
            )
            .ToListAsync(cancellationToken);
        foreach (var share in emptied)
            End(share, reason, now);
        await db.SaveChangesAsync(cancellationToken);
        return emptied.Count;
    }

    /// <summary>
    /// The space's shares still working whose file or folder is at or below <paramref name="folder"/>.
    /// </summary>
    private static async Task<List<PublicShare>> SharesAtOrBelowAsync(
        AccessDbContext db,
        int tenantId,
        string folder,
        CancellationToken cancellationToken
    )
    {
        var (self, below) = Patterns(folder);
        var rows = await db
            .PublicShares.Where(s =>
                s.TenantId == tenantId
                && s.Ended == null
                && s.Path != null
                && (
                    EF.Functions.Like(s.Path, self, SearchPredicateBuilder.LikeEscape)
                    || EF.Functions.Like(s.Path, below, SearchPredicateBuilder.LikeEscape)
                )
            )
            .ToListAsync(cancellationToken);
        return [.. rows.Where(s => FolderPolicy.IsSameOrBelow(s.Path!, folder))];
    }

    /// <summary>The items of the space's shares still working that are at or below <paramref name="folder"/>.</summary>
    private static async Task<List<PublicShareItem>> ItemsAtOrBelowAsync(
        AccessDbContext db,
        int tenantId,
        string folder,
        CancellationToken cancellationToken
    )
    {
        var (self, below) = Patterns(folder);
        var rows = await db
            .PublicShareItems.Where(i =>
                (
                    EF.Functions.Like(i.Path, self, SearchPredicateBuilder.LikeEscape)
                    || EF.Functions.Like(i.Path, below, SearchPredicateBuilder.LikeEscape)
                ) && db.PublicShares.Any(s => s.Id == i.ShareId && s.TenantId == tenantId && s.Ended == null)
            )
            .ToListAsync(cancellationToken);
        return [.. rows.Where(i => FolderPolicy.IsSameOrBelow(i.Path, folder))];
    }

    /// <summary>The <c>LIKE</c> patterns of a path itself and of what is below it.</summary>
    private static (string Self, string Below) Patterns(string folder)
    {
        var escaped = SearchPredicateBuilder.EscapeLike(folder);
        return (escaped, escaped + "/%");
    }

    /// <summary>Tells the caches of shares (the anonymous routes') that rows changed, when some did.</summary>
    private int Told(int changed)
    {
        if (changed > 0)
            changes.Changed();
        return changed;
    }
}
