using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The spaces of the network drive (agents/docs/features/webdav-server.md, §1): a space is found by its slug only,
/// never by a cookie or a header, and must be running with <c>WebDav:Enabled</c> on. Which spaces a request reaches,
/// for <c>/dav/</c>; which have WebDAV on, for the server's root and the exposure check.
/// </summary>
public sealed class DavSpaces(
    TenantRegistry registry,
    AccessService accounts,
    RightsEvaluator rights,
    MigrationCoordinator migration
)
{
    /// <summary>
    /// The space of <paramref name="slug"/> as the request reaches it (its rights may lack <c>files.webdav</c>: the
    /// caller tells); null when it is unknown, disabled, off, or not the request's (the same answer for each).
    /// </summary>
    public async Task<DavSpace?> OpenAsync(string slug, CurrentAccess current, CancellationToken cancellationToken)
    {
        var tenants = await accounts.GetCachedTenantsAsync(cancellationToken);
        var tenant = tenants.FirstOrDefault(t =>
            !t.Disabled && t.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase)
        );
        if (tenant is null || await RunningAsync(tenant.Id, cancellationToken) is not { } host)
            return null;
        current.UseSpace(tenant.Id);
        var state = await current.GetAsync();
        return state.TenantId == tenant.Id ? new DavSpace(tenant, state, host.Services) : null;
    }

    /// <summary>
    /// The spaces with WebDAV on where the request's account (and token) may use the network drive, for
    /// <c>/dav/</c>.
    /// </summary>
    public async Task<IReadOnlyList<TenantInfo>> ReachedAsync(HttpContext context)
    {
        var cancellationToken = context.RequestAborted;
        if (context.User.UserId() is not { } userId)
            return [];
        var token = BearerTokens.TokenOf(context);
        var reachable = await rights.GetTenantIdsAsync(userId, cancellationToken);
        var tenants = await accounts.GetCachedTenantsAsync(cancellationToken);
        List<TenantInfo> reached = [];
        foreach (var tenant in tenants.Where(t => !t.Disabled && reachable.Contains(t.Id)))
        {
            if (token?.TenantId is { } only && only != tenant.Id)
                continue;
            if (await RunningAsync(tenant.Id, cancellationToken) is null)
                continue;
            var access = await rights.GetAsync(new AccessSubject(tenant.Id, userId), cancellationToken);
            if (BearerTokens.Limited(access, token).Has(Rights.WebDav))
                reached.Add(tenant);
        }
        return reached;
    }

    /// <summary>
    /// The names of the spaces with WebDAV on; none while the install waits for its update (no space starts then).
    /// </summary>
    public async Task<IReadOnlyList<string>> NamesOnAsync(CancellationToken cancellationToken)
    {
        if (migration.IsBlocking)
            return [];
        List<string> names = [];
        foreach (var tenant in (await accounts.GetCachedTenantsAsync(cancellationToken)).Where(t => !t.Disabled))
        {
            if (await RunningAsync(tenant.Id, cancellationToken) is not null)
                names.Add(tenant.Name);
        }
        return names;
    }

    /// <summary>The running space <paramref name="tenantId"/> when its WebDAV is on; null otherwise.</summary>
    private async Task<TenantHost?> RunningAsync(int tenantId, CancellationToken cancellationToken) =>
        await registry.GetAsync(tenantId, cancellationToken) is { } host && IsOn(host.Services) ? host : null;

    private static bool IsOn(IServiceProvider services) =>
        services.GetRequiredService<IOptionsMonitor<SfeOptions>>().CurrentValue.WebDav.Enabled;
}
