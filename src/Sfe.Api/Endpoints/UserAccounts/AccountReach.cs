using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// Whether the caller may act on another account's sessions, links and the like: the rule of its password. A server
/// administrator (<c>server.users</c>) on any account; a space's administrator only on an account of that space alone,
/// never a server administrator's.
/// </summary>
internal static class AccountReach
{
    /// <summary>Null when the caller may; else 404 (not an account it sees) or 403.</summary>
    public static async Task<IResult?> CheckAsync(
        AccessService accounts,
        CurrentAccess current,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (await accounts.GetUserAsync(id, cancellationToken) is not { } target)
            return TypedResults.NotFound();
        if (state.Has(Rights.ManageUsers))
            return null;
        if (!AccessEndpoints.IsInTenant(target, state.TenantId))
            return TypedResults.NotFound();
        return AccessEndpoints.OwnedBy(target, state.TenantId) ? null : TypedResults.Forbid();
    }
}
