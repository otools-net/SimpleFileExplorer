using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Connections.Listings;

/// <summary>
/// What a <see cref="RemoteSnapshot"/> is the read of: a folder of a connection in one order, and the text its names
/// were filtered by (null for all).
/// </summary>
internal sealed record RemoteSnapshotKey(
    int ConnectionId,
    string Path,
    SortField Sort,
    bool Descending,
    string? Names = null
);
