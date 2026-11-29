using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Transfers;

namespace Otools.Net.Sfe.Core.Sync;

/// <summary>
/// The walk of one sync run (agents/docs/features/sync-jobs.md): the source folder by folder, depth first; in each,
/// the source's items, the target's and the job's records of that folder only are held, each file compared
/// (<see cref="SyncDecision"/>) and copied, replaced, taken as is or left alone, the records written as it goes. A
/// folder that fails is told and the walk goes on; the job's own folders missing, or an ended sign-in, stop it.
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

    private SyncJob Job => start.Job;

    public async Task RunAsync(CancellationToken token)
    {
        var from = await start.Source.GetAsync(Job.SourcePath, token);
        if (from is not { IsFolder: true })
            throw new SyncStoppedException($"The folder to copy, “{Shown(Job.SourcePath)}”, was not found.");
        var to = await start.Target.GetAsync(Job.TargetPath, token);
        if (to is not { IsFolder: true })
            throw new SyncStoppedException($"The folder to copy into, “{Shown(Job.TargetPath)}”, was not found.");
        await FolderAsync(new SyncFolder("", from.Path, to.Path, IsNew: false), token);
    }

    /// <summary>A folder's files compared, then its subfolders, one after the other.</summary>
    private async Task FolderAsync(SyncFolder folder, CancellationToken token)
    {
        progress.Folder = folder.Relative;
        var subfolders = await FilesAsync(folder, token);
        foreach (var (sub, there) in subfolders)
        {
            token.ThrowIfCancellationRequested();
            await SubfolderAsync(folder, sub, there, token);
        }
    }

    /// <summary>The folder's files handled; its subfolders, each with what is at the target under its name.</summary>
    private async Task<List<(TransferEntry Sub, TransferEntry? There)>> FilesAsync(
        SyncFolder folder,
        CancellationToken token
    )
    {
        var items = await ListAsync(start.Source, folder.From, token);
        var there = folder.IsNew ? [] : ByName(await ListAsync(start.Target, folder.To, token), start.TargetNames);
        var names = StringComparer.FromComparison(start.SourceNames);
        var known = await records.FolderAsync(Job.Id, folder.Relative, names, token);
        var files = new HashSet<string>(names);
        foreach (var file in items.Where(i => !i.IsFolder))
        {
            token.ThrowIfCancellationRequested();
            files.Add(file.Name);
            await FileAsync(
                folder,
                file,
                there.GetValueOrDefault(file.Name),
                known.GetValueOrDefault(file.Name),
                token
            );
        }
        await records.ForgetAsync([.. known.Values.Where(r => !files.Contains(r.Name))], token);
        return [.. items.Where(i => i.IsFolder).Select(sub => (sub, there.GetValueOrDefault(sub.Name)))];
    }

    private async Task SubfolderAsync(
        SyncFolder folder,
        TransferEntry sub,
        TransferEntry? there,
        CancellationToken token
    )
    {
        var path = LibraryClashes.Join(folder.Relative, sub.Name);
        if (there is { IsFolder: false })
        {
            progress.Conflict(path, "A file of that name is at the target: the folder was not copied.");
            logger.LogWarning("{Path}: a file of that name is at the target, the folder was not copied", path);
            return;
        }
        try
        {
            var made = there ?? await start.Target.CreateFolderAsync(folder.To, sub.Name, token);
            await FolderAsync(new SyncFolder(path, sub.Path, made.Path, IsNew: there is null), token);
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
        CancellationToken token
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
            await ActAsync(action, (folder, path), (file, there, record), token);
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
        CancellationToken token
    )
    {
        var (file, there, record) = item;
        switch (action)
        {
            case SyncAction.Conflict:
                Conflict(where.Path, there!);
                return;
            case SyncAction.Adopt:
                await records.SaveAsync(Job.Id, where.Folder.Relative, (file, there!), record, token);
                break;
            case SyncAction.Replace or SyncAction.Copy:
                if (action == SyncAction.Replace)
                    await start.Target.RemoveForReplaceAsync(there!, token);
                var written = await _placer.PlaceAsync(file, where.Folder.To, file.Name, token);
                await records.SaveAsync(Job.Id, where.Folder.Relative, (file, written), record, token);
                logger.LogInformation("{Action} {Path}", action == SyncAction.Copy ? "Copied" : "Replaced", where.Path);
                break;
        }
        progress.Count(action);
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

    /// <summary>A folder's items, all of them (one folder is held at a time per level).</summary>
    private static async Task<List<TransferEntry>> ListAsync(
        ITransferEndpoint side,
        string folder,
        CancellationToken token
    )
    {
        var items = new List<TransferEntry>();
        await foreach (var item in side.ListAsync(folder, token))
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
