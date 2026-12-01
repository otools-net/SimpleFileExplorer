using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>A link given to an external player, as its maker and administrators see it.</summary>
public sealed record ShareLinkInfo(long Id, int TenantId, string Path, DateTime Created, DateTime Expires);

/// <summary>One page of links, newest first; <paramref name="Next"/> asks for the page after it.</summary>
public sealed record ShareLinkPage(IReadOnlyList<ShareLinkInfo> Links, long? Next);

/// <summary>
/// The links given to external players (<see cref="ShareLink"/>, audit B9): made with their token, checked on each use,
/// listed and revoked by their maker or the maker's administrators, swept once expired. Links made before these rows
/// carry no id and work until they expire (seven days at most).
/// </summary>
public sealed class ShareLinkStore(IDbContextFactory<AccessDbContext> dbFactory, TimeProvider clock)
{
    /// <summary>Links on a page of the list.</summary>
    public const int PageSize = 50;

    /// <summary>Records a link about to be given; answers its id, which its token carries.</summary>
    public async Task<long> CreateAsync(
        int tenantId,
        int? userId,
        string path,
        DateTime expires,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var link = new ShareLink
        {
            TenantId = tenantId,
            UserId = userId,
            Path = path,
            Created = clock.GetUtcNow().UtcDateTime,
            Expires = expires,
        };
        db.ShareLinks.Add(link);
        await db.SaveChangesAsync(cancellationToken);
        return link.Id;
    }

    /// <summary>
    /// Whether the link still works: its row is there and not revoked (an account deleted takes its rows).
    /// </summary>
    public async Task<bool> WorksAsync(long id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.ShareLinks.AsNoTracking().AnyAsync(l => l.Id == id && l.Revoked == null, cancellationToken);
    }

    /// <summary>The links of an account that still work, newest first, from before <paramref name="before"/>.</summary>
    public async Task<ShareLinkPage> ListAsync(int userId, long? before, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var links = await db
            .ShareLinks.AsNoTracking()
            .Where(l => l.UserId == userId && l.Revoked == null && l.Expires > now && (before == null || l.Id < before))
            .OrderByDescending(l => l.Id)
            .Take(PageSize + 1)
            .Select(l => new ShareLinkInfo(l.Id, l.TenantId, l.Path, l.Created, l.Expires))
            .ToListAsync(cancellationToken);
        return links.Count > PageSize
            ? new ShareLinkPage(links[..PageSize], links[PageSize - 1].Id)
            : new ShareLinkPage(links, null);
    }

    /// <summary>Revokes one link of the account; false when it has none of that id.</summary>
    public async Task<bool> RevokeAsync(int userId, long id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        return await db
                .ShareLinks.Where(l => l.Id == id && l.UserId == userId && l.Revoked == null)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Revoked, now), cancellationToken) > 0;
    }

    /// <summary>Revokes every link of the account that still works; answers how many.</summary>
    public async Task<int> RevokeAllAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        return await db
            .ShareLinks.Where(l => l.UserId == userId && l.Revoked == null && l.Expires > now)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Revoked, now), cancellationToken);
    }

    /// <summary>Removes the rows of links expired for a day (their tokens are refused anyway).</summary>
    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var limit = clock.GetUtcNow().UtcDateTime.AddDays(-1);
        return await db.ShareLinks.Where(l => l.Expires < limit).ExecuteDeleteAsync(cancellationToken);
    }
}
