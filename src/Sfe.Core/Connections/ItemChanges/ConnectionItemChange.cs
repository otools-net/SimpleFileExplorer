namespace Otools.Net.Sfe.Core.Connections.ItemChanges;

/// <summary>Something SFE changed in a connection's files (<see cref="ConnectionChanges"/>).</summary>
/// <param name="ConnectionId">The connection changed.</param>
/// <param name="Capabilities">What its provider can do (whether it keeps ids, for one).</param>
/// <param name="Kind">What was done.</param>
/// <param name="Path">Where it was (moved, removed) or is (put), from the connection's root.</param>
/// <param name="Item">The item as the provider answered it (put, moved); null when removed.</param>
public sealed record ConnectionItemChange(
    int ConnectionId,
    ProviderCapabilities Capabilities,
    ConnectionItemChangeKind Kind,
    string Path,
    RemoteItem? Item
)
{
    /// <summary>A file written, or a folder made, at the item's path.</summary>
    public static ConnectionItemChange Put(int id, ProviderCapabilities capabilities, RemoteItem item) =>
        new(id, capabilities, ConnectionItemChangeKind.Put, item.Path, item);

    /// <summary>An item copied to the item's path.</summary>
    public static ConnectionItemChange Copied(int id, ProviderCapabilities capabilities, RemoteItem item) =>
        new(id, capabilities, ConnectionItemChangeKind.Copied, item.Path, item);

    /// <summary>An item moved or renamed from <paramref name="from"/> to the item's path.</summary>
    public static ConnectionItemChange Moved(int id, ProviderCapabilities capabilities, string from, RemoteItem item) =>
        new(id, capabilities, ConnectionItemChangeKind.Moved, from, item);

    /// <summary>An item removed from <paramref name="path"/>.</summary>
    public static ConnectionItemChange Removed(int id, ProviderCapabilities capabilities, string path) =>
        new(id, capabilities, ConnectionItemChangeKind.Removed, path, null);

    /// <summary>The folders whose listings changed: where it was, and where it is.</summary>
    public IEnumerable<string> Folders() =>
        Item is { } item && Kind == ConnectionItemChangeKind.Moved
            ? new[] { RemotePaths.Parent(Path), RemotePaths.Parent(item.Path) }.Distinct(StringComparer.Ordinal)
            : [RemotePaths.Parent(Path)];
}
