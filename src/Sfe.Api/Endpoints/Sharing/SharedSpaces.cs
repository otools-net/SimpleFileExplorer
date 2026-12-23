using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// The space and the owner a public share answers as (agents/docs/features/public-shares.md, §3): the share's own
/// space (never the visitor's session or headers), running, with shares on, on a server not in Local mode; its owner's
/// account enabled and holding <c>files.view</c> and <c>files.share</c> somewhere in that space now. The visitor's own
/// access is never asked.
/// </summary>
public sealed class SharedSpaces(
    TenantRegistry tenants,
    AccessService accounts,
    RightsEvaluator rights,
    ServerFiles serverFiles,
    IConfiguration configuration,
    MigrationCoordinator migration
)
{
    /// <summary>
    /// What <paramref name="share"/> may reach, as its owner now; null when its space or owner says no.
    /// </summary>
    internal async Task<SharedScope?> ScopeAsync(GuestShare share, CancellationToken cancellationToken)
    {
        if (ServerModes.IsLocal(configuration))
            return null;
        if (await tenants.GetAsync(share.TenantId, cancellationToken) is not { } host)
            return null;
        var services = host.Services;
        if (!IsOn(services))
            return null;
        if (await accounts.GetSessionUserAsync(share.UserId, cancellationToken) is not { Disabled: false } user)
            return null;

        var access = await rights.GetAsync(new AccessSubject(share.TenantId, user.Id), cancellationToken);
        if (!access.Has(Rights.ViewFiles) || !access.Has(Rights.Share))
            return null;
        return new SharedScope(
            share,
            new AccessState(host.Tenant, user, access),
            services.GetRequiredService<LibraryPaths>(),
            serverFiles,
            services.GetRequiredService<WorkFolder>(),
            services
        );
    }

    /// <summary>
    /// The names of the spaces with public links on, for the exposure check; none in Local mode, and none while the
    /// install waits for its update (no space starts then).
    /// </summary>
    public async Task<IReadOnlyList<string>> NamesOnAsync(CancellationToken cancellationToken)
    {
        if (ServerModes.IsLocal(configuration) || migration.IsBlocking)
            return [];
        List<string> names = [];
        foreach (var tenant in (await accounts.GetCachedTenantsAsync(cancellationToken)).Where(t => !t.Disabled))
        {
            if (await tenants.GetAsync(tenant.Id, cancellationToken) is { } host && IsOn(host.Services))
                names.Add(tenant.Name);
        }
        return names;
    }

    private static bool IsOn(IServiceProvider services) =>
        services.GetRequiredService<IOptionsMonitor<SfeOptions>>().CurrentValue.Shares.Enabled;
}
