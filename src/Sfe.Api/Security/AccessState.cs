using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;

namespace Otools.Net.Sfe.Api.Security;

/// <param name="Tenant">The library the request works in; null before the first start created one.</param>
/// <param name="User">The signed-in account; null for a visitor without one.</param>
/// <param name="Access">What the request may do there.</param>
public sealed record AccessState(TenantInfo? Tenant, SessionUser? User, EffectiveAccess Access)
{
    /// <summary>The library's id; 0 when there is none.</summary>
    public int TenantId => Tenant?.Id ?? 0;

    /// <summary>Whether the request has <paramref name="right"/> in its library.</summary>
    public bool Has(string right) => Access.Has(right);
}
