using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Quotas;

/// <summary>
/// The accounts of a space with their home folders (as <see cref="HomeFolderService"/> resolves them), their limits
/// and their last counts, read in a few queries whatever the number of accounts.
/// </summary>
internal static class QuotaHomes
{
    /// <summary>One megabyte, as limits are typed.</summary>
    public const long Megabyte = 1024L * 1024;

    /// <summary>The space's accounts: members of its groups, and those who chose a home folder there.</summary>
    public static async Task<List<QuotaAccount>> LoadAsync(
        AccessDbContext db,
        int tenantId,
        CancellationToken cancellationToken
    )
    {
        var defaultLimit = await db
            .Tenants.Where(t => t.Id == tenantId)
            .Select(t => t.DefaultQuotaMegabytes)
            .FirstOrDefaultAsync(cancellationToken);
        var memberIds = db.GroupMembers.Where(m => m.Group!.TenantId == tenantId).Select(m => m.UserId);
        var chosen = await db
            .HomeFolders.Where(h => h.TenantId == tenantId)
            .ToDictionaryAsync(h => h.UserId, h => h.Path, cancellationToken);
        var chosenIds = chosen.Keys.ToList();
        var users = await db
            .Users.Where(u => memberIds.Contains(u.Id) || chosenIds.Contains(u.Id))
            .Select(u => new
            {
                u.Id,
                u.UserName,
                u.DisplayName,
            })
            .ToListAsync(cancellationToken);
        var defaults = await db
            .GroupMembers.Where(m => m.Group!.TenantId == tenantId && m.Group.HomeFolder != null)
            .Select(m => new GroupDefault(m.UserId, m.Group!.Name, m.Group.BuiltIn, m.Group.HomeFolder!))
            .ToListAsync(cancellationToken);
        var rows = await db
            .StorageQuotas.Where(q => q.TenantId == tenantId)
            .ToDictionaryAsync(q => q.UserId, cancellationToken);

        return users
            .Select(user =>
            {
                rows.TryGetValue(user.Id, out var row);
                var account = new QuotaAccount
                {
                    UserId = user.Id,
                    UserName = user.UserName,
                    DisplayName = user.DisplayName,
                    Home = chosen.TryGetValue(user.Id, out var own)
                        ? own
                        : DefaultHome(defaults, user.Id, user.UserName),
                    OwnLimitMegabytes = row?.LimitMegabytes,
                    CountedBytes = row?.UsedBytes,
                    CountedPath = row?.CountedPath,
                    CountedAt = row?.CountedAt,
                };
                account.LimitBytes = LimitBytes(account.OwnLimitMegabytes, defaultLimit);
                return account;
            })
            .ToList();
    }

    /// <summary>The limit that applies: the account's own (0 = none), else the space's default (0 = none).</summary>
    public static long? LimitBytes(long? own, long? spaceDefault) =>
        (own ?? spaceDefault) is > 0 and var megabytes ? megabytes * Megabyte : null;

    private static string? DefaultHome(List<GroupDefault> defaults, int userId, string userName) =>
        HomeFolderService.First(defaults.Where(d => d.UserId == userId), d => d.BuiltIn, d => d.Group) is { } first
            ? HomeFolderService.Expand(first.Template, userName)
            : null;

    private sealed record GroupDefault(int UserId, string Group, BuiltInGroup? BuiltIn, string Template);
}
