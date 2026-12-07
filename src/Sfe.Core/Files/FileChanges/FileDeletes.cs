using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.FileChanges;

/// <summary>
/// Deletes asked by the web client: a file or folder of the library to the trash or for good
/// (<see cref="Trash"/>), never the root, kept in the activity. The routes have checked the rights and folder rules of
/// the person.
/// </summary>
public sealed class FileDeletes(
    LibraryPaths paths,
    ScanCoordinator scans,
    Trash trash,
    ActivityRecorder activity,
    ILogger<FileOperations> logger
)
{
    /// <summary>
    /// Deletes the file or folder <paramref name="path"/>: to the trash, or for good with <paramref name="permanent"/>
    /// (the routes decide it from the request and <see cref="FileManagementOptions.DeletePermanently"/>). A link is
    /// deleted as a link.
    /// </summary>
    public async Task<FileOperationResult> DeleteAsync(
        string? path,
        bool permanent,
        FileActor actor,
        CancellationToken cancellationToken = default
    )
    {
        if (!ExistingItem.TryFind(paths, path, out var existing))
            return FileOperationResult.Fail(FileOperationStatus.NotFound, "The file or folder was not found.");
        var (full, canonical, isFolder) = existing;

        using var operation = scans.TryBeginOperation(full);
        if (operation is null)
            return FileOperations.ScanRunning();
        var name = Path.GetFileName(full);
        try
        {
            int? trashId = null;
            if (permanent)
                await trash.DeleteForGoodAsync(full, canonical, isFolder, actor, cancellationToken);
            else
                trashId = await trash.MoveInAsync(full, canonical, isFolder, actor, cancellationToken);
            activity.Item(ActivityKind.Deleted, actor, new ActivityItem(full, isFolder));
            return new FileOperationResult(FileOperationStatus.Done, TrashId: trashId);
        }
        catch (LinksInsideException)
        {
            return FileOperationResult.Fail(
                FileOperationStatus.TrashUnavailable,
                $"“{name}” can't go to the trash: it is on another drive and holds links. "
                    + $"Delete it permanently instead?"
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "{Account} could not delete {Path}", actor.Name, canonical);
            return FileOperations.DiskFailure(ex, $"“{name}” could not be deleted");
        }
    }
}
