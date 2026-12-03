using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Connections.Indexing.IndexListings;

/// <summary>Where a page of an index listing begins: the folder's row, the order, the filter and the offset.</summary>
/// <param name="ConnectionId">The connection.</param>
/// <param name="FolderId">The folder's row.</param>
/// <param name="Sort">The order.</param>
/// <param name="Descending">Whether it is reversed.</param>
/// <param name="Filter">What folder rules leave out, as a text (<see cref="IndexListingFilter.Signature"/>).</param>
/// <param name="Offset">How many rows come before the page.</param>
internal sealed record IndexListingKey(
    int ConnectionId,
    long FolderId,
    SortField Sort,
    bool Descending,
    string Filter,
    int Offset
);
