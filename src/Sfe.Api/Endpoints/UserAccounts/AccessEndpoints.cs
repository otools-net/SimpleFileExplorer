using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// Accounts, groups and guest access. A space's administrators (<see cref="Rights.ManageMembers"/>) manage the
/// request's space; server administrators may name any space with <c>tenant</c>, so that they manage every space from
/// wherever they are.
/// </summary>
public static class AccessEndpoints
{
    internal const string TenantParameter =
        "`tenant`: the id of another space than the request's one (server administrators only).";

    /// <summary>Maps the access routes (<c>/access</c>…).</summary>
    public static RouteGroupBuilder MapAccessEndpoints(this RouteGroupBuilder api)
    {
        var access = api.MapGroup("/access").WithTags("Access");

        access
            .MapGet("/rights", GetRightsAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers, Rights.ManageTenants)
            .WithName("GetRights")
            .WithSummary("Every right, with those the server and the space switch off.")
            .WithDescription(TenantParameter);

        AccessUserEndpoints.MapUsers(access);

        AccessGroupEndpoints.MapGroups(access);

        access
            .MapGet("/tenant", GetTenantAccessAsync)
            .RequireRight(Rights.ManageMembers)
            .WithName("GetTenantAccess")
            .WithSummary("Guest access of the space and the rights switched off in it.");

        access
            .MapPut("/tenant/guest-access", SetGuestAccessAsync)
            .RequireRight(Rights.ManageMembers)
            .WithName("SetGuestAccess")
            .WithSummary(
                "Opens the space to visitors without an account (with its Guests group's rights), or closes it."
            );

        return api;
    }

    private static async Task<Results<Ok<RightsCatalogInfo>, NotFound>> GetRightsAsync(
        CurrentAccess current,
        AccessService accounts,
        IOptionsMonitor<RightOptions> rights,
        CancellationToken cancellationToken,
        int? tenant = null
    )
    {
        var state = await current.GetAsync();
        if (SpaceOf(state, tenant) is not { } space)
            return TypedResults.NotFound();
        var disabledHere =
            space == state.TenantId
                ? state.Tenant?.DisabledRights ?? []
                : (await accounts.GetTenantAsync(space, cancellationToken))?.DisabledRights;
        if (disabledHere is null)
            return TypedResults.NotFound();

        var disabled = rights.CurrentValue.Disabled;
        return TypedResults.Ok(
            new RightsCatalogInfo(
                RightCatalog.All,
                RightCatalog.All.Where(r => RightCatalog.MatchesAny(disabled, r.Id)).Select(r => r.Id).ToList(),
                disabledHere
            )
        );
    }

    private static async Task<Results<Ok<TenantAccessInfo>, NotFound>> GetTenantAccessAsync(
        CurrentAccess current,
        IOptionsMonitor<SecurityOptions> security
    )
    {
        var state = await current.GetAsync();
        return state.Tenant is { } tenant
            ? TypedResults.Ok(
                new TenantAccessInfo(
                    tenant.Id,
                    tenant.Name,
                    tenant.GuestAccess,
                    security.CurrentValue.AnonymousGuests,
                    tenant.DisabledRights
                )
            )
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<TenantAccessInfo>, NotFound>> SetGuestAccessAsync(
        AccessService accounts,
        CurrentAccess current,
        IOptionsMonitor<SecurityOptions> security,
        GuestAccessChange change,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        return await accounts.SetGuestAccessAsync(state.TenantId, change.GuestAccess, cancellationToken) is { } tenant
            ? TypedResults.Ok(
                new TenantAccessInfo(
                    tenant.Id,
                    tenant.Name,
                    tenant.GuestAccess,
                    security.CurrentValue.AnonymousGuests,
                    tenant.DisabledRights
                )
            )
            : TypedResults.NotFound();
    }

    /// <summary>
    /// The space a request is about: the request's own without <paramref name="tenant"/>, any other for server
    /// administrators (<see cref="Rights.ManageTenants"/>); null when the caller may not manage the one named.
    /// </summary>
    internal static int? SpaceOf(AccessState state, int? tenant) =>
        tenant is not { } id || id == state.TenantId ? state.TenantId
        : state.Has(Rights.ManageTenants) ? id
        : null;

    /// <summary>
    /// Only those who manage every account (<see cref="Rights.ManageUsers"/>) put accounts of other spaces, or of none,
    /// in a space's groups, as with <see cref="AccessUserEndpoints.UpdateUserAsync"/>.
    /// </summary>
    internal static bool MembersOfSpaceOnly(AccessState state) => !state.Has(Rights.ManageUsers);

    internal static bool IsInTenant(UserInfo user, int tenantId) => user.Groups.Any(g => g.TenantId == tenantId);

    /// <summary>
    /// The account belongs to this space alone and is no server administrator: its administrators may change it all.
    /// </summary>
    internal static bool OwnedBy(UserInfo user, int tenantId) =>
        !user.IsServerAdmin && user.Groups.All(g => g.TenantId == tenantId);
}
