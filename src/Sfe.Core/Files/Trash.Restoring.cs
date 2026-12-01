using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>Restoring an entry: the disk, then what it had (rules, default tags, tags) given back.</summary>
public sealed partial class Trash
{
    /// <summary>
    /// Puts an entry back where it was (its folder made again if it is gone; " (2)" added when the name is taken
    /// there), with the tags of its files and a folder's rules; a folder is then scanned to index the rest.
    /// </summary>
    public async Task<FileOperationResult> RestoreAsync(
        int id,
        FileActor actor,
        CancellationToken cancellationToken = default
    )
    {
        if (await FindEntryWithTagsAsync(id, cancellationToken) is not { } entry)
            return FileOperationResult.Fail(FileOperationStatus.NotFound, "It is no longer in the trash.");
        var stored = StoragePath(entry);
        if (!File.Exists(stored) && !Directory.Exists(stored))
        {
            return FileOperationResult.Fail(
                FileOperationStatus.NotFound,
                $"“{entry.Name}” is no longer in the trash's folder: it can't be restored."
            );
        }

        var parent = ParentOf(entry.Path);
        if (!paths.TryResolve(parent, out var parentFull))
        {
            return FileOperationResult.Fail(
                FileOperationStatus.Failed,
                $"The folder “{parent}” it was in can't be used any more."
            );
        }

        Restored? restored;
        using (var operation = scans.TryBeginOperation(parentFull))
        {
            if (operation is null)
            {
                return FileOperationResult.Fail(
                    FileOperationStatus.ScanRunning,
                    "A scan is running over the folder it was in: try again when it has finished."
                );
            }

            if (!TryPutBack(new RestoreSource(entry, stored, parent, parentFull), actor, out restored, out var refusal))
                return refusal;
            // Back on the disk: what follows can't undo it.
            await GiveBackWhatItHadAsync(entry, restored);
        }

        // The rest of a folder is indexed by a scan of it (none starts while another scan runs: the next one does).
        if (entry.IsFolder)
            scans.TryStart(restored.TargetPath, TaskTrigger.Automatic);
        logger.LogInformation(
            "{Account} restored {Path} from the trash as {Target}",
            actor.Name,
            entry.Path,
            restored.TargetPath
        );
        return new FileOperationResult(
            FileOperationStatus.Done,
            browser.ToItem(entry.IsFolder ? new DirectoryInfo(restored.Target) : new FileInfo(restored.Target))
        );
    }

    /// <summary>The tagged files of a restored entry are indexed at once and get their tags back.</summary>
    private async Task GiveTagsBackAsync(TrashEntry entry, string target, CancellationToken cancellationToken)
    {
        if (entry.Tags.Count == 0)
            return;
        var byFile = entry
            .Tags.GroupBy(
                t =>
                    t.Path.Length == 0
                        ? target
                        : Path.Combine(target, t.Path.Replace('/', Path.DirectorySeparatorChar)),
                LibraryPaths.PathComparer
            )
            .ToDictionary(g => g.Key, g => g.Select(t => t.TagId).Distinct().ToList(), LibraryPaths.PathComparer);
        var ids = await indexer.IndexFilesAsync([.. byFile.Keys], cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var known = (await db.Tags.Select(t => t.Id).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var (file, tagIds) in byFile)
        {
            if (!ids.TryGetValue(file, out var fileId))
                continue;
            var existing = await db
                .FileTags.Where(l => l.FileId == fileId)
                .Select(l => l.TagId)
                .ToListAsync(cancellationToken);
            foreach (var tagId in tagIds.Where(known.Contains).Except(existing))
                db.FileTags.Add(new FileTag { FileId = fileId, TagId = tagId });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<TrashEntry?> FindEntryWithTagsAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TrashEntries.Include(t => t.Tags)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    /// <summary>
    /// The entry's file or folder moved back from the trash: where it went, or why it could not (no free name, links
    /// inside that can't cross drives, the disk refused).
    /// </summary>
    private bool TryPutBack(
        RestoreSource source,
        FileActor actor,
        [NotNullWhen(true)] out Restored? restored,
        [NotNullWhen(false)] out FileOperationResult? refusal
    )
    {
        var entry = source.Entry;
        refusal = null;
        try
        {
            restored = MoveBack(source);
        }
        catch (LinksInsideException ex)
        {
            restored = null;
            refusal = FileOperationResult.Fail(
                FileOperationStatus.Failed,
                $"“{entry.Name}” can't be restored: {ex.Message}"
            );
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            restored = null;
            logger.LogWarning(ex, "{Account} could not restore {Path} from the trash", actor.Name, entry.Path);
            refusal = FileOperations.DiskFailure(ex, $"“{entry.Name}” could not be restored");
            return false;
        }

        if (restored is null)
        {
            refusal = FileOperationResult.Fail(
                FileOperationStatus.Exists,
                $"There is already a file or folder named “{entry.Name}” there."
            );
            return false;
        }
        return true;
    }

    /// <summary>The move back, under its own name or beside what took it; null when no free name is left.</summary>
    private static Restored? MoveBack(RestoreSource source)
    {
        var (entry, stored, parent, parentFull) = source;
        Directory.CreateDirectory(parentFull);
        var name = IsTaken(Path.Combine(parentFull, entry.Name))
            ? FileNames.KeepBoth(entry.Name, entry.IsFolder, n => IsTaken(Path.Combine(parentFull, n)))
            : entry.Name;
        if (name is null)
            return null;

        var restored = new Restored(Path.Combine(parentFull, name), parent.Length == 0 ? name : $"{parent}/{name}");
        FileTree.Move(stored, restored.Target, entry.IsFolder);
        return restored;
    }

    private static bool IsTaken(string full) => File.Exists(full) || Directory.Exists(full);

    /// <summary>
    /// What a restored entry had, given back: its trash folder deleted, a folder's rules and default tags, its files'
    /// tags (each best effort), then the entry forgotten.
    /// </summary>
    private async Task GiveBackWhatItHadAsync(TrashEntry entry, Restored restored)
    {
        TryDeleteHolder(entry);
        if (entry.IsFolder)
            await GiveFolderSettingsBackAsync(entry, restored.TargetPath);
        try
        {
            await IndexAndGiveTagsBackAsync(entry, restored.Target);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The tags of {Path} could not be given back", restored.TargetPath);
        }
        await using (var forget = await dbFactory.CreateDbContextAsync())
            await forget.TrashEntries.Where(t => t.Id == entry.Id).ExecuteDeleteAsync();
        Changed(restored.Target);
        TellEntriesChanged();
    }

    /// <summary>A file is indexed at once (one file); a folder by the scan after the restore.</summary>
    private async Task IndexAndGiveTagsBackAsync(TrashEntry entry, string target)
    {
        if (!entry.IsFolder)
            await indexer.IndexFilesAsync([target], CancellationToken.None);
        await GiveTagsBackAsync(entry, target, CancellationToken.None);
    }

    /// <summary>A restored folder's rules and default tags put back, each best effort.</summary>
    private async Task GiveFolderSettingsBackAsync(TrashEntry entry, string targetPath)
    {
        if (rules is not null && tenant.TenantId is { } tenantId)
        {
            await TryGiveBackAsync<KeptFolderRule>(
                entry.Rules,
                kept => rules.PutBackAsync(tenantId, targetPath, kept, CancellationToken.None),
                ex => logger.LogWarning(ex, "The folder rules of {Path} could not be given back", targetPath)
            );
        }
        // Before indexing: the files restored get them, as they had.
        await TryGiveBackAsync<KeptDefaultTag>(
            entry.DefaultTags,
            kept => defaultTags.PutBackAsync(targetPath, kept, CancellationToken.None),
            ex => logger.LogWarning(ex, "The default tags of {Path} could not be given back", targetPath)
        );
    }

    /// <summary>What was kept as JSON in the entry (when anything was) handed to <paramref name="putBack"/>.</summary>
    private static async Task TryGiveBackAsync<T>(
        string? json,
        Func<List<T>, Task> putBack,
        Action<Exception> logFailure
    )
    {
        if (json is null)
            return;
        try
        {
            await putBack(JsonSerializer.Deserialize<List<T>>(json) ?? []);
        }
        catch (Exception ex)
        {
            logFailure(ex);
        }
    }

    /// <summary>An entry to restore: the entry, where its file is in the trash, the folder it was in.</summary>
    private sealed record RestoreSource(TrashEntry Entry, string Stored, string Parent, string ParentFull);

    /// <summary>Where a restored entry went: its full and its relative path.</summary>
    private sealed record Restored(string Target, string TargetPath);
}
