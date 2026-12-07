using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Files.Writing;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Files.StreamedWrites;

/// <summary>
/// A file written by <see cref="StreamedFiles"/> placed under its name (agents/docs/features/webdav-server.md, PUT):
/// a new file indexed at once; over a file, the old content moved to the trash as a previous version (or replaced,
/// when the caller keeps none) and the file's index row kept, so its tags, rating and favourites stay. Under the scan
/// gate; the listings are told, and a new file is kept in the activity.
/// </summary>
public sealed class StreamedPlacing(
    ScanCoordinator scans,
    ContentSwaps swaps,
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    SpaceQuotas quotas,
    ActivityRecorder activity,
    ILogger<StreamedPlacing> logger
)
{
    /// <summary>
    /// Places <paramref name="file"/> as <paramref name="request"/> says: Done (a new file), Replaced (with the
    /// previous version's trash entry when one was kept), or why not.
    /// </summary>
    public async Task<(StreamedStatus Status, int? TrashId)> PlaceAsync(
        StreamedFile file,
        StreamedPlace request,
        CancellationToken cancellationToken
    )
    {
        using var operation = scans.TryBeginOperation(file.Target);
        if (operation is null)
            return (StreamedStatus.ScanRunning, null);
        if (Directory.Exists(file.Target))
            return (StreamedStatus.IsFolder, null);
        var there = new FileInfo(file.Target);
        try
        {
            if (!there.Exists)
                return (await PlaceNewAsync(file, request, cancellationToken), null);
            if (!request.MayReplace)
                return (StreamedStatus.Exists, null);
            if (there.LinkTarget is not null || there.IsReadOnly)
                return (StreamedStatus.Unwritable, null);
            // An empty file has nothing to keep (Windows makes one before sending the content).
            var keep = request.KeepVersion && there.Length > 0;
            quotas.Wrote(file.Target, file.Written - there.Length);
            var trashId = await swaps.PutInPlaceAsync(file.Partial, file.Target, file.Canonical, keep, request.Actor);
            file.Placed = true;
            SetModified(file, request);
            await swaps.RefreshAsync(file.Target, file.Canonical);
            logger.LogInformation("{Account} wrote {Path} over its content", request.Actor.Name, file.Canonical);
            return (StreamedStatus.Replaced, trashId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "{Account} could not write {Path}", request.Actor.Name, file.Canonical);
            return (StreamedStatus.Failed, null);
        }
    }

    private async Task<StreamedStatus> PlaceNewAsync(
        StreamedFile file,
        StreamedPlace request,
        CancellationToken cancellationToken
    )
    {
        File.Move(file.Partial, file.Target, overwrite: false);
        file.Placed = true;
        quotas.Wrote(file.Target, file.Written);
        SetModified(file, request);
        try
        {
            await indexer.IndexFilesAsync([file.Target], cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not index the new file {Path}: the next scan does", file.Canonical);
        }
        browser.Invalidate(Path.GetDirectoryName(file.Target)!);
        logger.LogInformation("{Account} wrote the new file {Path}", request.Actor.Name, file.Canonical);
        activity.Item(ActivityKind.Added, request.Actor, new ActivityItem(file.Target, IsFolder: false));
        return StreamedStatus.Done;
    }

    private void SetModified(StreamedFile file, StreamedPlace request)
    {
        if (request.Modified is not { } modified)
            return;
        try
        {
            File.SetLastWriteTimeUtc(file.Target, modified.UtcDateTime);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            logger.LogDebug(ex, "Could not set the date of {Path}", file.Canonical);
        }
    }
}
