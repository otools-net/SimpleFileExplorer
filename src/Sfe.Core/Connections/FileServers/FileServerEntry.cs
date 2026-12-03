namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>A file or folder as a file server tells it (<see cref="IFileServerSession"/>).</summary>
/// <param name="Name">Its name in its folder.</param>
/// <param name="IsFolder">A folder, not a file.</param>
/// <param name="Length">Bytes of a file; null for a folder or when not told.</param>
/// <param name="Modified">UTC; null when not told.</param>
/// <param name="IsLink">A link: shown as what it points at, but deleted as a link (what it points at is kept).</param>
public sealed record FileServerEntry(
    string Name,
    bool IsFolder,
    long? Length = null,
    DateTime? Modified = null,
    bool IsLink = false
);
