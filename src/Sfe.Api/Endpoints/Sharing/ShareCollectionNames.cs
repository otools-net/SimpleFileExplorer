using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Collections;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// The names of the collections that links give, for the lists of links (A3.3): read from each space's index when
/// the list is asked, so a collection renamed shows its new name. One query per space of a page (at most 50 links).
/// A space that can't be read, or a collection gone, leaves the name out.
/// </summary>
public sealed class ShareCollectionNames(TenantRegistry tenants, ILogger<ShareCollectionNames> logger)
{
    /// <summary><paramref name="shares"/> with the names of their collections.</summary>
    public async Task<IReadOnlyList<PublicShareInfo>> FillAsync(
        IReadOnlyList<PublicShareInfo> shares,
        CancellationToken cancellationToken
    )
    {
        var names = new Dictionary<(int Tenant, int Id), string>();
        foreach (var space in shares.Where(s => s.CollectionId is not null).GroupBy(s => s.TenantId))
        {
            var ids = space.Select(s => s.CollectionId!.Value).Distinct().ToList();
            foreach (var (id, name) in await NamesAsync(space.Key, ids, cancellationToken))
                names[(space.Key, id)] = name;
        }
        if (names.Count == 0)
            return shares;
        return
        [
            .. shares.Select(s =>
                s.CollectionId is { } id && names.TryGetValue((s.TenantId, id), out var name)
                    ? s with
                    {
                        CollectionName = name,
                    }
                    : s
            ),
        ];
    }

    /// <summary>One share with the name of its collection.</summary>
    public async Task<PublicShareInfo> FillAsync(PublicShareInfo share, CancellationToken cancellationToken) =>
        (await FillAsync([share], cancellationToken))[0];

    private async Task<IReadOnlyDictionary<int, string>> NamesAsync(
        int tenantId,
        IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken
    )
    {
        try
        {
            if (await tenants.GetAsync(tenantId, cancellationToken) is not { } host)
                return new Dictionary<int, string>();
            return await host.Services.GetRequiredService<CollectionStore>().NamesAsync(ids, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Public shares: the names of the collections of space #{Tenant} can't be read",
                tenantId
            );
            return new Dictionary<int, string>();
        }
    }
}
