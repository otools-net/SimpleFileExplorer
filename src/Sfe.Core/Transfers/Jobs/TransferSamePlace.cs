using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Core.Transfers.Jobs;

/// <summary>
/// A transfer within one connection (<see cref="TransferStart.SamePlace"/>: its provider can't move or copy on its
/// side): what the library's jobs refuse or decide by themselves there. A folder never goes into itself (the walk would
/// never end), a move into the folder it is in is already done, and a copy into its own folder keeps both without
/// asking (replacing would take the source away).
/// </summary>
internal static class TransferSamePlace
{
    /// <summary>The result of an item that can't go into <paramref name="folder"/>; null when it can.</summary>
    public static FileJobItem? Refusal(TransferStart start, string path, TransferEntry entry, string folder)
    {
        if (!start.SamePlace)
            return null;
        var comparison = start.PathComparison;
        if (entry.IsFolder && RemotePaths.IsInTree(folder, entry.Path, comparison))
            return new FileJobItem(path, null, FileOperationStatus.Failed, $"“{entry.Name}” can't go into itself.");
        if (start.Kind == FileJobKind.Move && string.Equals(RemotePaths.Parent(entry.Path), folder, comparison))
            return new FileJobItem(path, entry.Path, FileOperationStatus.Skipped, $"“{entry.Name}” is already there.");
        return null;
    }

    /// <summary>What has the item's name at the target is the item itself: a copy into its own folder.</summary>
    public static bool IsItself(TransferStart start, TransferEntry entry, TransferEntry existing) =>
        start.SamePlace && string.Equals(entry.Path, existing.Path, start.PathComparison);
}
