using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The libraries (spaces): listed, cached, made, changed, deleted, and the rights granted on an upgrade (see
/// <see cref="AccessService"/>).
/// </summary>
public sealed partial class AccessService
{
    /// <summary>Every library, read on each request to find the request's one: cached until the next change.</summary>
    public async Task<IReadOnlyList<TenantInfo>> GetCachedTenantsAsync(CancellationToken cancellationToken = default)
    {
        var version = changes.Version;
        if (_tenants is { } cached && cached.Version == version)
            return cached.Tenants;

        var tenants = await GetTenantsAsync(cancellationToken);
        _tenants = (version, tenants);
        return tenants;
    }

    /// <summary>Every library.</summary>
    public async Task<IReadOnlyList<TenantInfo>> GetTenantsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tenants = await db
            .Tenants.AsNoTracking()
            .Include(t => t.DisabledRights)
            .OrderByDescending(t => t.IsDefault)
            .ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);
        return tenants.Select(ToInfo).ToList();
    }

    /// <summary>The library of that id; null when there is none.</summary>
    public async Task<TenantInfo?> GetTenantAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return
            await db
                .Tenants.AsNoTracking()
                .Include(t => t.DisabledRights)
                .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
                is { } tenant
            ? ToInfo(tenant)
            : null;
    }

    /// <summary>The library of that address name; null when there is none.</summary>
    public async Task<TenantInfo?> FindTenantAsync(string slug, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var lowered = slug.Trim().ToLowerInvariant();
        return
            await db
                .Tenants.AsNoTracking()
                .Include(t => t.DisabledRights)
                .FirstOrDefaultAsync(t => t.Slug == lowered, cancellationToken)
                is { } tenant
            ? ToInfo(tenant)
            : null;
    }

    /// <summary>
    /// The library of the configuration, created on the first start of a version with accounts: the existing index,
    /// tags and settings become its own, unchanged.
    /// </summary>
    public async Task<TenantInfo> EnsureDefaultTenantAsync(string name, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var existing = await db
            .Tenants.AsNoTracking()
            .Include(t => t.DisabledRights)
            .FirstOrDefaultAsync(t => t.IsDefault, cancellationToken);
        if (existing is not null)
            return ToInfo(existing);

        var tenant = NewTenants.Create(name, DefaultTenantSlug);
        tenant.IsDefault = true;
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return ToInfo(tenant);
    }

    /// <summary>
    /// Rights added to the catalog after a space was created (<see cref="RightDefinition.Since"/>) go to its built-in
    /// groups as a new space would have them, once: a right an administrator took away later is not given back.
    /// </summary>
    /// <returns>The spaces updated.</returns>
    public async Task<int> GrantNewRightsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var outdated = await db
            .Tenants.Where(t => (t.RightsRevision ?? 0) < RightCatalog.Revision)
            .Include(t => t.Groups.Where(g => g.BuiltIn != null))
                .ThenInclude(g => g.Rights)
            .ToListAsync(cancellationToken);
        foreach (var tenant in outdated)
        {
            var since = tenant.RightsRevision ?? 0;
            foreach (var group in tenant.Groups)
            {
                foreach (
                    var right in RightCatalog.TenantRights.Where(r =>
                        r.Since > since && r.DefaultGroups.Contains(group.BuiltIn!.Value)
                    )
                )
                {
                    if (group.Rights.All(r => r.Right != right.Id))
                        group.Rights.Add(new GroupRight { Right = right.Id });
                }
            }

            tenant.RightsRevision = RightCatalog.Revision;
        }

        if (outdated.Count == 0)
            return 0;
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return outdated.Count;
    }

    /// <summary>
    /// The checks of <see cref="CreateTenantAsync"/> (all but the folder's), nothing created: null when the space would
    /// be created, else why not.
    /// </summary>
    public async Task<AccessResult<TenantInfo>?> CheckNewTenantAsync(
        TenantInput input,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var named = await NewTenants.CheckAsync(db, input, cancellationToken);
        return named.Status == AccessStatus.Ok ? null : named.As<TenantInfo>();
    }

    /// <summary>Makes a library at <paramref name="root"/>, with its built-in groups.</summary>
    public async Task<AccessResult<TenantInfo>> CreateTenantAsync(
        TenantInput input,
        string root,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var named = await NewTenants.CheckAsync(db, input, cancellationToken);
        if (named.Status != AccessStatus.Ok)
            return named.As<TenantInfo>();

        var tenant = NewTenants.Create(named.Value.Name, named.Value.Slug);
        tenant.Root = root;
        tenant.GuestAccess = input.GuestAccess;
        tenant.Disabled = input.Disabled;
        tenant.DisabledRights = (input.DisabledRights ?? [])
            .Distinct()
            .Select(r => new TenantDisabledRight { Right = r })
            .ToList();
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return AccessResult<TenantInfo>.Ok(ToInfo(tenant));
    }

    /// <summary>
    /// Changes the name, the guest access, the disabled rights and the status of a library (not its slug or root).
    /// </summary>
    public async Task<AccessResult<TenantInfo>> UpdateTenantAsync(
        int id,
        TenantInput input,
        CancellationToken cancellationToken = default
    )
    {
        var name = input.Name?.Trim();
        if (NewTenants.NameError(name) is { } nameError)
            return AccessResult<TenantInfo>.Invalid("name", nameError);
        if (NewTenants.DisabledRightsError(input.DisabledRights) is { } error)
            return AccessResult<TenantInfo>.Invalid("disabledRights", error);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tenant = await db
            .Tenants.Include(t => t.DisabledRights)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (tenant is null)
            return AccessResult<TenantInfo>.Missing();
        if (input.Disabled && tenant.IsDefault)
            return AccessResult<TenantInfo>.Conflict("The first space cannot be disabled.");

        tenant.Name = name!;
        tenant.GuestAccess = input.GuestAccess;
        tenant.Disabled = input.Disabled;
        if (input.DisabledRights is { } rights)
        {
            tenant.DisabledRights.Clear();
            tenant.DisabledRights.AddRange(
                rights.Distinct().Select(r => new TenantDisabledRight { TenantId = id, Right = r })
            );
        }

        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return AccessResult<TenantInfo>.Ok(ToInfo(tenant));
    }

    /// <summary>
    /// Lets visitors without an account in, or not (the part of a library its own administrators change).
    /// </summary>
    public async Task<TenantInfo?> SetGuestAccessAsync(
        int id,
        bool guestAccess,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tenant = await db
            .Tenants.Include(t => t.DisabledRights)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (tenant is null)
            return null;

        tenant.GuestAccess = guestAccess;
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return ToInfo(tenant);
    }

    /// <summary>Forgets a library's groups and settings (its index database and caches are left on the disk).</summary>
    public async Task<AccessResult<TenantInfo>> DeleteTenantAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tenant = await db
            .Tenants.Include(t => t.DisabledRights)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (tenant is null)
            return AccessResult<TenantInfo>.Missing();
        if (tenant.IsDefault)
            return AccessResult<TenantInfo>.Conflict("The first space cannot be deleted.");

        db.Tenants.Remove(tenant);
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return AccessResult<TenantInfo>.Ok(ToInfo(tenant));
    }
}
