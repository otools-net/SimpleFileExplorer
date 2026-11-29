namespace Otools.Net.Sfe.Core.Sync;

/// <summary>An item a mirror run deletes at the target once the walk ends (written to a file meanwhile).</summary>
/// <param name="At">Its path at the target.</param>
/// <param name="Path">Relative to the job's folders.</param>
/// <param name="Folder">A folder, deleted with all it holds.</param>
/// <param name="Files">Its files: 1 for a file.</param>
/// <param name="Bytes">Bytes of its files.</param>
public sealed record SyncDeletion(string At, string Path, bool Folder, long Files, long Bytes)
{
    public SyncListItem ToListItem() => new(SyncAction.Delete, Path, Folder, Bytes, Folder ? Files : null);
}
