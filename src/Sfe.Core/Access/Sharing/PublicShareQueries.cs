using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// The public shares listed, newest first and paged by id (<see cref="PageSize"/>): an account's own, with their links,
/// and a space's, for its administrators. Ended and expired shares are listed until the sweep removes them, so their
/// owners see why a link stopped.
/// </summary>
public sealed class PublicShareQueries(IDbContextFactory<AccessDbContext> dbFactory, PublicShareViews views)
{
    /// <summary>Shares on a page of a list.</summary>
    public const int PageSize = 50;

    /// <summary>The account's shares, in every space, from before <paramref name="before"/>.</summary>
    public async Task<PublicSharePage> ListOwnAsync(int userId, long? before, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await PageAsync(db, db.PublicShares.Where(s => s.UserId == userId), before, true, cancellationToken);
    }

    /// <summary>
    /// The shares of the space <paramref name="tenantId"/> (every space's when null), without their links, from before
    /// <paramref name="before"/>.
    /// </summary>
    public async Task<PublicSharePage> ListSpaceAsync(int? tenantId, long? before, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var shares = db.PublicShares.Where(s => tenantId == null || s.TenantId == tenantId);
        return await PageAsync(db, shares, before, false, cancellationToken);
    }

    /// <summary>One of the account's shares with its items; null when it has none of that id.</summary>
    public async Task<PublicShareDetail?> GetOwnAsync(int userId, long id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await PublicShareViews
            .Rows(db, db.PublicShares.AsNoTracking().Where(s => s.Id == id && s.UserId == userId))
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
            return null;
        // At most Shares:MaxItems (1 000) rows: the cap of a share.
        var items = await db
            .PublicShareItems.AsNoTracking()
            .Where(i => i.ShareId == id)
            .OrderBy(i => i.Position)
            .Select(i => i.Path)
            .ToListAsync(cancellationToken);
        return new PublicShareDetail(views.Of(row, withLink: true), items);
    }

    /// <summary>One page of <paramref name="shares"/>, newest first, from before <paramref name="before"/>.</summary>
    private async Task<PublicSharePage> PageAsync(
        AccessDbContext db,
        IQueryable<PublicShare> shares,
        long? before,
        bool withLinks,
        CancellationToken cancellationToken
    )
    {
        var page = shares
            .AsNoTracking()
            .Where(s => before == null || s.Id < before)
            .OrderByDescending(s => s.Id)
            .Take(PageSize + 1);
        // Ordered again here: the join of the owners' names may lose the order of the page it reads.
        var rows = (await PublicShareViews.Rows(db, page).ToListAsync(cancellationToken))
            .OrderByDescending(r => r.Share.Id)
            .ToList();
        var listed = rows.Take(PageSize).Select(r => views.Of(r, withLinks)).ToList();
        return new PublicSharePage(listed, rows.Count > PageSize ? listed[^1].Id : null);
    }
}
