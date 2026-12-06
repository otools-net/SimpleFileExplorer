using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// How many working public shares an account made of one file or folder, for its details panel
/// (agents/docs/features/details-panel.md). Reads the account's shares of the space only (its own, few), and compares
/// their paths as the host's file system does, as <see cref="PublicShareTargets"/> does.
/// </summary>
public sealed class PublicShareCounts(IDbContextFactory<AccessDbContext> dbFactory, TimeProvider clock)
{
    /// <summary>
    /// The shares of the account <paramref name="userId"/> in the space <paramref name="tenantId"/> whose target is
    /// <paramref name="path"/> (root-relative), neither ended nor expired. Shares of items chosen one by one are not
    /// counted.
    /// </summary>
    public async Task<int> CountOwnAsync(
        int userId,
        int tenantId,
        string path,
        CancellationToken cancellationToken = default
    )
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var targets = await db
            .PublicShares.AsNoTracking()
            .Where(s => s.UserId == userId && s.TenantId == tenantId && s.Path != null && s.Ended == null)
            .Where(s => s.Expires == null || s.Expires > now)
            .Select(s => s.Path!)
            .ToListAsync(cancellationToken);
        return targets.Count(target => LibraryPaths.PathComparer.Equals(target, path));
    }
}
