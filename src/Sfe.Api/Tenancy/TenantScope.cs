using Otools.Net.Sfe.Api.Security;

namespace Otools.Net.Sfe.Api.Tenancy;

/// <summary>
/// The services of the request's library, found once its session is known (<see cref="TenantMiddleware"/>).
/// </summary>
public sealed class TenantScope(TenantRegistry registry, CurrentAccess current)
{
    private TenantHost? _host;

    /// <summary>The request's library; throws when it has none.</summary>
    public TenantHost Host =>
        _host
        ?? throw new InvalidOperationException(
            "The request's library is not known (it is unavailable, or the request is not an API one)."
        );

    /// <summary>Finds the request's library, started; null when the request has none.</summary>
    public async Task<TenantHost?> InitializeAsync(CancellationToken cancellationToken)
    {
        var state = await current.GetAsync();
        _host = state.Tenant is null ? null : await registry.GetAsync(state.TenantId, cancellationToken);
        return _host;
    }
}
