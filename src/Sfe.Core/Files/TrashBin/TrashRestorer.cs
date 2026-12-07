using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// Restoring trash entries: the file or folder put back where it was, then what it had (a folder's rules and default
/// tags, its files' tags) given back.
/// </summary>
public sealed class TrashRestorer(
    LibraryPaths paths,
    LibraryBrowser browser,
    ScanCoordinator scans,
    TrashStorage storage,
    TrashIndex index,
    TrashFolderSettings folderSettings,
    TrashChanges changes,
    ILogger<Trash> logger
)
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
        if (await storage.FindWithTagsAsync(id, cancellationToken) is not { } entry)
            return FileOperationResult.Fail(FileOperationStatus.NotFound, "It is no longer in the trash.");
        var stored = storage.StoragePath(entry);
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
        changes.Restored(actor, restored.Target, entry.IsFolder);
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

    private static string ParentOf(string path) =>
        path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : string.Empty;

    /// <summary>
    /// What a restored entry had, given back: its trash folder deleted, a folder's rules and default tags, its files'
    /// tags (each best effort), then the entry forgotten.
    /// </summary>
    private async Task GiveBackWhatItHadAsync(TrashEntry entry, Restored restored)
    {
        storage.TryDeleteHolder(entry);
        if (entry.IsFolder)
            await folderSettings.GiveBackAsync(entry, restored.TargetPath);
        await TryGiveTagsBackAsync(entry, restored);
        await storage.DeleteRowAsync(entry.Id, CancellationToken.None);
        changes.FolderChanged(restored.Target);
        changes.TellEntriesChanged();
    }

    /// <summary>The restored files indexed and given their tags, ratings and favourites back; best effort.</summary>
    private async Task TryGiveTagsBackAsync(TrashEntry entry, Restored restored)
    {
        try
        {
            await index.IndexAndGiveTagsBackAsync(entry, restored.Target);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The tags of {Path} could not be given back", restored.TargetPath);
        }
    }

    /// <summary>An entry to restore: the entry, where its file is in the trash, the folder it was in.</summary>
    private sealed record RestoreSource(TrashEntry Entry, string Stored, string Parent, string ParentFull);

    /// <summary>Where a restored entry went: its full and its relative path.</summary>
    private sealed record Restored(string Target, string TargetPath);
}
