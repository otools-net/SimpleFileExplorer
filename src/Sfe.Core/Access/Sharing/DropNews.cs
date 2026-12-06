using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// The files that guests sent through an account's drop links since it was last told
/// (agents/docs/features/file-drop.md): one line per link, taken once. The browser that takes them records one
/// notification per link, so a guest sending a hundred files makes one notification, not a hundred.
/// </summary>
public sealed class DropNews(IDbContextFactory<AccessDbContext> dbFactory)
{
    /// <summary>
    /// The drop links of the account <paramref name="userId"/> in the space <paramref name="tenantId"/> that received
    /// files it wasn't told of, now marked told: a second caller at the same time gets none of them.
    /// </summary>
    public async Task<IReadOnlyList<DropNewsItem>> TakeAsync(
        int userId,
        int tenantId,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // The account's own drop links with news: a few rows.
        var waiting = await db
            .PublicShares.AsNoTracking()
            .Where(s => s.UserId == userId && s.TenantId == tenantId && s.Kind == PublicShareKind.Drop)
            .Where(s => s.DroppedFiles > (s.DropsTold ?? 0))
            .Select(s => new
            {
                s.Id,
                s.Label,
                s.Path,
                Files = s.DroppedFiles ?? 0,
                Told = s.DropsTold,
                s.LastDropped,
            })
            .ToListAsync(cancellationToken);

        var taken = new List<DropNewsItem>();
        foreach (var share in waiting.OrderBy(s => s.Id))
        {
            // Taken only when no other caller took it meanwhile.
            var claimed = await db
                .PublicShares.Where(s => s.Id == share.Id && s.DropsTold == share.Told)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.DropsTold, share.Files), cancellationToken);
            if (claimed > 0)
            {
                var files = share.Files - (share.Told ?? 0);
                taken.Add(new DropNewsItem(share.Id, share.Label, share.Path ?? "", files, share.LastDropped));
            }
        }
        return taken;
    }
}
