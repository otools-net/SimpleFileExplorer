namespace Otools.Net.Sfe.Core.Sync;

/// <summary>A folder a sync run compares.</summary>
/// <param name="Relative">Relative to the job's folders (the records' <c>Folder</c>; "" for their root).</param>
/// <param name="From">Its path at the source.</param>
/// <param name="To">Its path at the target.</param>
/// <param name="IsNew">Made at the target by this run: nothing to list there.</param>
internal sealed record SyncFolder(string Relative, string From, string To, bool IsNew);
