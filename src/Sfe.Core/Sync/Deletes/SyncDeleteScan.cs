using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.Runs;
using Otools.Net.Sfe.Core.Transfers;
using Otools.Net.Sfe.Core.Transfers.Jobs;

namespace Otools.Net.Sfe.Core.Sync.Deletes;

/// <summary>
/// Finds what a mirror run deletes in one folder of the target (agents/docs/features/sync-jobs.md): the items the
/// source folder doesn't have, but those left out (the job's patterns, partial files). A folder to delete is walked to
/// count its files (one folder's items at a time); when it holds an item left out, it stays and its other items are
/// deleted one by one. Each find is told (<paramref name="found"/>); nothing is deleted here.
/// </summary>
internal sealed class SyncDeleteScan(
    ITransferEndpoint target,
    SyncExclusions exclusions,
    SyncProgress progress,
    Func<SyncDeletion, Task> found,
    ILogger logger
)
{
    /// <param name="relative">The folder, relative to the job's folders.</param>
    /// <param name="there">The target folder's items.</param>
    /// <param name="sourceNames">The source folder's names, compared by the target's rule for case.</param>
    /// <param name="cancellationToken">Stops the scan.</param>
    public async Task FolderAsync(
        string relative,
        IEnumerable<TransferEntry> there,
        IReadOnlySet<string> sourceNames,
        CancellationToken cancellationToken
    )
    {
        foreach (var item in there)
        {
            var path = LibraryClashes.Join(relative, item.Name);
            if (sourceNames.Contains(item.Name) || LeftOut(path, item))
                continue;
            cancellationToken.ThrowIfCancellationRequested();
            if (!item.IsFolder)
            {
                await found(new SyncDeletion(item.Path, path, Folder: false, 1, item.Size ?? 0));
                continue;
            }
            try
            {
                if (await WalkAsync(item, path, cancellationToken) is { } whole)
                    await found(whole);
            }
            catch (RemoteStorageException failure) when (failure.Kind != RemoteErrorKind.CredentialsEnded)
            {
                progress.Fail(path, failure.Message);
                logger.LogWarning("{Path} at the target could not be read: {Problem}", path, failure.Message);
            }
        }
    }

    /// <summary>Items the source has nothing to say about: left as they are.</summary>
    public bool LeftOut(string path, TransferEntry item) =>
        LibraryPaths.IsPartial(item.Name) || exclusions.Excludes(path);

    /// <summary>
    /// A folder to delete: the whole of it when nothing in it is left out; else null, its other items told one by
    /// one.
    /// </summary>
    private async Task<SyncDeletion?> WalkAsync(TransferEntry folder, string path, CancellationToken cancellationToken)
    {
        var (parts, whole) = (new List<SyncDeletion>(), true);
        await foreach (var item in target.ListAsync(folder.Path, cancellationToken))
        {
            var itemPath = LibraryClashes.Join(path, item.Name);
            if (LeftOut(itemPath, item))
            {
                whole = false;
            }
            else if (!item.IsFolder)
            {
                progress.TargetFiles(1);
                parts.Add(new SyncDeletion(item.Path, itemPath, Folder: false, 1, item.Size ?? 0));
            }
            else if (await WalkAsync(item, itemPath, cancellationToken) is { } sub)
            {
                parts.Add(sub);
            }
            else
            {
                whole = false;
            }
        }
        if (whole)
            return new SyncDeletion(folder.Path, path, Folder: true, parts.Sum(p => p.Files), parts.Sum(p => p.Bytes));
        foreach (var part in parts)
            await found(part);
        return null;
    }
}
