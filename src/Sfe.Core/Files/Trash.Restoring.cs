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
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entry = await db
            .TrashEntries.Include(t => t.Tags)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (entry is null)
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

        string target;
        string targetPath;
        using (var operation = scans.TryBeginOperation(parentFull))
        {
            if (operation is null)
            {
                return FileOperationResult.Fail(
                    FileOperationStatus.ScanRunning,
                    "A scan is running over the folder it was in: try again when it has finished."
                );
            }

            try
            {
                Directory.CreateDirectory(parentFull);
                var name =
                    File.Exists(Path.Combine(parentFull, entry.Name))
                    || Directory.Exists(Path.Combine(parentFull, entry.Name))
                        ? FileNames.KeepBoth(entry.Name, entry.IsFolder, n =>
                            File.Exists(Path.Combine(parentFull, n)) || Directory.Exists(Path.Combine(parentFull, n))
                        )
                        : entry.Name;
                if (name is null)
                {
                    return FileOperationResult.Fail(
                        FileOperationStatus.Exists,
                        $"There is already a file or folder named “{entry.Name}” there."
                    );
                }

                target = Path.Combine(parentFull, name);
                targetPath = parent.Length == 0 ? name : $"{parent}/{name}";
                FileTree.Move(stored, target, entry.IsFolder);
            }
            catch (LinksInsideException ex)
            {
                return FileOperationResult.Fail(
                    FileOperationStatus.Failed,
                    $"“{entry.Name}” can't be restored: {ex.Message}"
                );
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "{Account} could not restore {Path} from the trash", actor.Name, entry.Path);
                return FileOperations.DiskFailure(ex, $"“{entry.Name}” could not be restored");
            }

            // Back on the disk: what follows can't undo it.
            TryDeleteHolder(entry);
            if (entry.IsFolder && entry.Rules is { } json && rules is not null && tenant.TenantId is { } tenantId)
            {
                try
                {
                    await rules.PutBackAsync(
                        tenantId,
                        targetPath,
                        JsonSerializer.Deserialize<List<KeptFolderRule>>(json) ?? [],
                        CancellationToken.None
                    );
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "The folder rules of {Path} could not be given back", targetPath);
                }
            }
            // Before indexing: the files restored get them, as they had.
            if (entry.IsFolder && entry.DefaultTags is { } defaults)
            {
                try
                {
                    await defaultTags.PutBackAsync(
                        targetPath,
                        JsonSerializer.Deserialize<List<KeptDefaultTag>>(defaults) ?? [],
                        CancellationToken.None
                    );
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "The default tags of {Path} could not be given back", targetPath);
                }
            }
            try
            {
                // A file is indexed at once (one file); a folder by the scan below.
                if (!entry.IsFolder)
                    await indexer.IndexFilesAsync([target], CancellationToken.None);
                await GiveTagsBackAsync(entry, target, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The tags of {Path} could not be given back", targetPath);
            }
            await using (var forget = await dbFactory.CreateDbContextAsync())
                await forget.TrashEntries.Where(t => t.Id == entry.Id).ExecuteDeleteAsync();
            Changed(target);
            TellEntriesChanged();
        }

        // The rest of a folder is indexed by a scan of it (none starts while another scan runs: the next one does).
        if (entry.IsFolder)
            scans.TryStart(targetPath, TaskTrigger.Automatic);
        logger.LogInformation(
            "{Account} restored {Path} from the trash as {Target}",
            actor.Name,
            entry.Path,
            targetPath
        );
        return new FileOperationResult(
            FileOperationStatus.Done,
            browser.ToItem(entry.IsFolder ? new DirectoryInfo(target) : new FileInfo(target))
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
}
