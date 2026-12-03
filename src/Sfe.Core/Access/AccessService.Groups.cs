using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The groups of a library: listed, made, changed, deleted, and their members (see <see cref="AccessService"/>).
/// </summary>
public sealed partial class AccessService
{
    /// <param name="tenantId">The space's groups; null = those of every space (the account editor of server
    /// administrators).</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public async Task<IReadOnlyList<GroupInfo>> GetGroupsAsync(
        int? tenantId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Groups.AsNoTracking().Include(g => g.Rights).Include(g => g.Members).AsQueryable();
        if (tenantId is { } tenant)
            query = query.Where(g => g.TenantId == tenant);
        var groups = await query.ToListAsync(cancellationToken);
        return groups
            .OrderBy(g => g.TenantId)
            .ThenBy(g => g.BuiltIn is null)
            .ThenBy(g => g.BuiltIn)
            .ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(ToInfo)
            .ToList();
    }

    /// <param name="tenantId">The library the group is made in.</param>
    /// <param name="input">The group's values.</param>
    /// <param name="membersOfTenantOnly">
    /// A library's own administrator: only accounts already in one of the library's groups may join (see
    /// <see cref="UpdateGroupAsync"/>).
    /// </param>
    /// <param name="cancellationToken">Stops the change.</param>
    public async Task<AccessResult<GroupInfo>> CreateGroupAsync(
        int tenantId,
        GroupInput input,
        bool membersOfTenantOnly = false,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.Tenants.AnyAsync(t => t.Id == tenantId, cancellationToken))
            return AccessResult<GroupInfo>.Missing();

        var group = new UserGroup { TenantId = tenantId };
        if (await GroupChanges.ApplyAsync(db, group, input, membersOfTenantOnly, cancellationToken) is { } error)
            return error.As<GroupInfo>();

        db.Groups.Add(group);
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return AccessResult<GroupInfo>.Ok(ToInfo(group));
    }

    /// <param name="tenantId">The library the group is in.</param>
    /// <param name="id">The group's id.</param>
    /// <param name="input">The group's new values; null ones keep theirs.</param>
    /// <param name="membersOfTenantOnly">
    /// A library's own administrator: only accounts already in one of the library's groups may join. Otherwise they
    /// could take in an account of another library (or of none), become the only library it belongs to, and then
    /// change its password.
    /// </param>
    /// <param name="cancellationToken">Stops the change.</param>
    public async Task<AccessResult<GroupInfo>> UpdateGroupAsync(
        int tenantId,
        int id,
        GroupInput input,
        bool membersOfTenantOnly = false,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var group = await db
            .Groups.Include(g => g.Rights)
            .Include(g => g.Members)
            .FirstOrDefaultAsync(g => g.Id == id && g.TenantId == tenantId, cancellationToken);
        if (group is null)
            return AccessResult<GroupInfo>.Missing();
        if (await GroupChanges.ApplyAsync(db, group, input, membersOfTenantOnly, cancellationToken) is { } error)
            return error.As<GroupInfo>();

        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return AccessResult<GroupInfo>.Ok(ToInfo(group));
    }

    /// <summary>Deletes a group of the library, unless it is a built-in one.</summary>
    public async Task<AccessResult<GroupInfo>> DeleteGroupAsync(
        int tenantId,
        int id,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var group = await db
            .Groups.Include(g => g.Rights)
            .Include(g => g.Members)
            .FirstOrDefaultAsync(g => g.Id == id && g.TenantId == tenantId, cancellationToken);
        if (group is null)
            return AccessResult<GroupInfo>.Missing();
        if (group.BuiltIn is not null)
            return AccessResult<GroupInfo>.Conflict("Built-in groups cannot be deleted.");

        // Its folder rules (the library's and the connections') first: the database doesn't cascade to them.
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await GroupRules.DeleteAsync(db, id, cancellationToken);
            db.Groups.Remove(group);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
        changes.Changed();
        return AccessResult<GroupInfo>.Ok(ToInfo(group));
    }

    /// <summary>The built-in group of a library (e.g. where the setup puts the first administrator).</summary>
    public async Task<GroupInfo?> GetBuiltInGroupAsync(
        int tenantId,
        BuiltInGroup builtIn,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return
            await db
                .Groups.AsNoTracking()
                .Include(g => g.Rights)
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.TenantId == tenantId && g.BuiltIn == builtIn, cancellationToken)
                is { } group
            ? ToInfo(group)
            : null;
    }

    /// <summary>Adds an account to a group (no-op when it is in it already).</summary>
    public async Task AddToGroupAsync(int userId, int groupId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, cancellationToken))
            return;
        db.GroupMembers.Add(new GroupMember { GroupId = groupId, UserId = userId });
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
    }
}
