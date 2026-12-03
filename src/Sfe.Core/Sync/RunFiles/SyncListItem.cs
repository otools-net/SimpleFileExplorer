namespace Otools.Net.Sfe.Core.Sync.RunFiles;

/// <summary>A line of a dry run's list: what the run would do with one file or folder.</summary>
/// <param name="Action">
/// <see cref="SyncAction.Copy"/>, <see cref="SyncAction.Replace"/>, <see cref="SyncAction.Delete"/> or
/// <see cref="SyncAction.Conflict"/> (left alone).
/// </param>
/// <param name="Path">Relative to the job's folders.</param>
/// <param name="Folder">A folder deleted with all it holds.</param>
/// <param name="Size">Bytes of the file, or of the folder's files; null when unknown.</param>
/// <param name="Files">The files of a folder deleted; null for a file.</param>
public sealed record SyncListItem(SyncAction Action, string Path, bool Folder, long? Size, long? Files);
