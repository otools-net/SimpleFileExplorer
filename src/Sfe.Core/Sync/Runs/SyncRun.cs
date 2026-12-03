using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Sync.Deletes;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.RunFiles;
using Otools.Net.Sfe.Core.Transfers;
using Otools.Net.Sfe.Core.Transfers.Jobs;

namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>
/// The walk of one sync run (agents/docs/features/sync-jobs.md): the source folder by folder, depth first; in each,
/// the source's items, the target's and the job's records of that folder only are held, each file compared
/// (<see cref="SyncDecision"/>) and copied, replaced, taken as is or left alone, the records written as it goes. A
/// folder that fails is told and the walk goes on; the job's own folders missing, or an ended sign-in, stop it. A
/// mirror writes what the source no longer has to a file as it walks, deleted after the walk when the guards let it
/// (<see cref="SyncGuards"/>). A dry run writes nothing but its list of what it would do.
/// </summary>
internal sealed class SyncRun(SyncStart start, SyncRecords records, SyncProgress progress, JobRun job, ILogger logger)
{
    private readonly TransferFilePlacer _placer = new(
        job,
        new TransferSides(start.Source, start.Target),
        start.MaxFileMegabytes,
        logger
    );

    private readonly bool _sameHashes = start.Source.HashName is { } kind && kind == start.Target.HashName;
    private readonly SyncExclusions _exclusions = SyncExclusions.Of(start.Job.Exclusions);
    private SyncLineWriter<SyncListItem>? _list;
    private SyncLineWriter<SyncDeletion>? _deletes;
    private SyncDeleteScan? _scan;

    private SyncJob Job => start.Job;
    private bool Mirror => Job.Mode == SyncMode.Mirror;
    private bool DryRun => start.DryRun;

    /// <returns>Why a mirror's deletes were held (or would be, in a dry run); null when they weren't.</returns>
    public async Task<string?> RunAsync(CancellationToken cancellationToken)
    {
        var (from, to) = await RootsAsync(cancellationToken);
        await using (_list = DryRun ? new SyncLineWriter<SyncListItem>(start.ListFile!) : null)
        await using (_deletes = Mirror && !DryRun ? new SyncLineWriter<SyncDeletion>(start.DeletesFile!) : null)
        {
            _scan = Mirror ? new SyncDeleteScan(start.Target, _exclusions, progress, FoundAsync, logger) : null;
            await FolderAsync(new SyncFolder("", from.Path, to.Path, IsNew: false), cancellationToken);
        }
        if (!Mirror)
            return null;
        var held = SyncGuards.Held(Job, progress.Tally(), start.AllowDeletes);
        if (held is null && !DryRun)
            await new SyncDeletePass(start, records, progress, logger).RunAsync(start.DeletesFile!, cancellationToken);
        return held;
    }

    private async Task<(TransferEntry From, TransferEntry To)> RootsAsync(CancellationToken cancellationToken)
    {
        var from = await start.Source.GetAsync(Job.SourcePath, cancellationToken);
        if (from is not { IsFolder: true })
            throw new SyncStoppedException($"The folder to copy, “{Shown(Job.SourcePath)}”, was not found.");
        var to = await start.Target.GetAsync(Job.TargetPath, cancellationToken);
        if (to is not { IsFolder: true })
            throw new SyncStoppedException($"The folder to copy into, “{Shown(Job.TargetPath)}”, was not found.");
        return (from, to);
    }

    /// <summary>A folder's files compared, then its subfolders, one after the other.</summary>
    private async Task FolderAsync(SyncFolder folder, CancellationToken cancellationToken)
    {
        progress.Folder = folder.Relative;
        var subfolders = await FilesAsync(folder, cancellationToken);
        foreach (var (sub, there) in subfolders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await SubfolderAsync(folder, sub, there, cancellationToken);
        }
    }

    /// <summary>The folder's files handled; its subfolders, each with what is at the target under its name.</summary>
    private async Task<List<(TransferEntry Sub, TransferEntry? There)>> FilesAsync(
        SyncFolder folder,
        CancellationToken cancellationToken
    )
    {
        var items = await SourceListAsync(folder.From, cancellationToken);
        List<TransferEntry> listed = folder.IsNew ? [] : await ListAsync(start.Target, folder.To, cancellationToken);
        var there = ByName(listed, start.TargetNames);
        var names = StringComparer.FromComparison(start.SourceNames);
        var known = await records.FolderAsync(Job.Id, folder.Relative, names, cancellationToken);
        var files = new HashSet<string>(names);
        var kept = items.Where(i => !Skipped(LibraryClashes.Join(folder.Relative, i.Name), i)).ToList();
        foreach (var file in kept.Where(i => !i.IsFolder))
        {
            cancellationToken.ThrowIfCancellationRequested();
            files.Add(file.Name);
            progress.SourceFile();
            var (target, record) = (there.GetValueOrDefault(file.Name), known.GetValueOrDefault(file.Name));
            await FileAsync(folder, file, target, record, cancellationToken);
        }
        await records.ForgetAsync([.. known.Values.Where(r => !files.Contains(r.Name))], cancellationToken);
        if (_scan is not null && !folder.IsNew)
            await ScanAsync(folder.Relative, items, listed, cancellationToken);
        return [.. kept.Where(i => i.IsFolder).Select(sub => (sub, there.GetValueOrDefault(sub.Name)))];
    }

    /// <summary>A mirror's look at the target folder: its files counted, what the source lacks found.</summary>
    private async Task ScanAsync(
        string relative,
        List<TransferEntry> items,
        List<TransferEntry> listed,
        CancellationToken cancellationToken
    )
    {
        var counted = listed.Count(i => !i.IsFolder && !_scan!.LeftOut(LibraryClashes.Join(relative, i.Name), i));
        progress.TargetFiles(counted);
        var sourceNames = new HashSet<string>(
            items.Select(i => i.Name),
            StringComparer.FromComparison(start.TargetNames)
        );
        await _scan!.FolderAsync(relative, listed, sourceNames, cancellationToken);
    }

    /// <summary>A source item left out: a partial file (silently), or one the job's patterns name.</summary>
    private bool Skipped(string path, TransferEntry item)
    {
        if (LibraryPaths.IsPartial(item.Name))
            return true;
        if (!_exclusions.Excludes(path))
            return false;
        progress.Exclude();
        return true;
    }

    /// <summary>Something to delete found at the target: kept for after the walk, or listed by a dry run.</summary>
    private async Task FoundAsync(SyncDeletion deletion)
    {
        progress.ToDelete(deletion.Files);
        if (!DryRun)
        {
            await _deletes!.WriteAsync(deletion, CancellationToken.None);
            return;
        }
        progress.Deleted(deletion.Files);
        await _list!.WriteAsync(deletion.ToListItem(), CancellationToken.None);
    }

    private async Task SubfolderAsync(
        SyncFolder folder,
        TransferEntry sub,
        TransferEntry? there,
        CancellationToken cancellationToken
    )
    {
        var path = LibraryClashes.Join(folder.Relative, sub.Name);
        if (there is { IsFolder: false })
        {
            progress.Conflict(path, "A file of that name is at the target: the folder was not copied.");
            logger.LogWarning("{Path}: a file of that name is at the target, the folder was not copied", path);
            await ListAsync(new SyncListItem(SyncAction.Conflict, path, Folder: true, null, null));
            return;
        }
        try
        {
            // A dry run makes no folder: what it would hold is all new.
            var made = there
                ?? (DryRun ? null : await start.Target.CreateFolderAsync(folder.To, sub.Name, cancellationToken));
            var to = made?.Path ?? LibraryClashes.Join(folder.To, sub.Name);
            await FolderAsync(new SyncFolder(path, sub.Path, to, IsNew: there is null), cancellationToken);
        }
        catch (RemoteStorageException failure) when (failure.Kind != RemoteErrorKind.CredentialsEnded)
        {
            Failed(path, failure);
        }
    }

    private async Task FileAsync(
        SyncFolder folder,
        TransferEntry file,
        TransferEntry? there,
        SyncRecord? record,
        CancellationToken cancellationToken
    )
    {
        var path = LibraryClashes.Join(folder.Relative, file.Name);
        if (!file.Downloadable)
        {
            progress.LeaveOut(path, "It has no content to copy (an online document).");
            return;
        }
        var action = SyncDecision.Decide(file, there, record, _sameHashes);
        try
        {
            await ActAsync(action, (folder, path), (file, there, record), cancellationToken);
        }
        catch (RemoteStorageException failure) when (failure.Kind != RemoteErrorKind.CredentialsEnded)
        {
            Failed(path, failure);
        }
    }

    private async Task ActAsync(
        SyncAction action,
        (SyncFolder Folder, string Path) where,
        (TransferEntry File, TransferEntry? There, SyncRecord? Record) item,
        CancellationToken cancellationToken
    )
    {
        var (file, there, record) = item;
        switch (action)
        {
            case SyncAction.Conflict:
                Conflict(where.Path, there!);
                await ListAsync(new SyncListItem(action, where.Path, Folder: false, file.Size, null));
                return;
            case SyncAction.Adopt when !DryRun:
                await records.SaveAsync(Job.Id, where.Folder.Relative, (file, there!), record, cancellationToken);
                break;
            case SyncAction.Replace or SyncAction.Copy when DryRun:
                await ListAsync(new SyncListItem(action, where.Path, Folder: false, file.Size, null));
                break;
            case SyncAction.Replace or SyncAction.Copy:
                if (action == SyncAction.Replace)
                    await start.Target.RemoveForReplaceAsync(there!, cancellationToken);
                var written = await _placer.PlaceAsync(file, where.Folder.To, file.Name, cancellationToken);
                await records.SaveAsync(Job.Id, where.Folder.Relative, (file, written), record, cancellationToken);
                logger.LogInformation("{Action} {Path}", action == SyncAction.Copy ? "Copied" : "Replaced", where.Path);
                break;
        }
        progress.Count(action);
    }

    /// <summary>A line of a dry run's list (nothing otherwise).</summary>
    private async Task ListAsync(SyncListItem item)
    {
        if (_list is not null)
            await _list.WriteAsync(item, CancellationToken.None);
    }

    private void Conflict(string path, TransferEntry there)
    {
        var message = there.IsFolder
            ? "A folder of that name is at the target: the file was not copied."
            : "It was changed at the target since the job last wrote it: left as it is there.";
        progress.Conflict(path, message);
        logger.LogWarning("{Path}: {Problem}", path, message);
    }

    private void Failed(string path, RemoteStorageException failure)
    {
        progress.Fail(path, failure.Message);
        logger.LogWarning("{Path} was not synced: {Problem}", path, failure.Message);
    }

    /// <summary>A folder of the source; one that can't be listed leaves what it holds unknown (no deletes).</summary>
    private async Task<List<TransferEntry>> SourceListAsync(string folder, CancellationToken cancellationToken)
    {
        try
        {
            return await ListAsync(start.Source, folder, cancellationToken);
        }
        catch (RemoteStorageException)
        {
            progress.SourceUnread();
            throw;
        }
    }

    /// <summary>A folder's items, all of them (one folder is held at a time per level).</summary>
    private static async Task<List<TransferEntry>> ListAsync(
        ITransferEndpoint side,
        string folder,
        CancellationToken cancellationToken
    )
    {
        var items = new List<TransferEntry>();
        await foreach (var item in side.ListAsync(folder, cancellationToken))
            items.Add(item);
        return items;
    }

    private static Dictionary<string, TransferEntry> ByName(List<TransferEntry> items, StringComparison names)
    {
        var byName = new Dictionary<string, TransferEntry>(StringComparer.FromComparison(names));
        foreach (var item in items)
            byName.TryAdd(item.Name, item);
        return byName;
    }

    private static string Shown(string path) => path.Length == 0 ? "/" : path;
}
