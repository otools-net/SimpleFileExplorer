using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// The copies of the library's file jobs (<see cref="FileJobs"/>): the free space checked, the copy written as
/// <c>name.sfe-partial</c> with its progress told to open listings, given its name when whole (nothing half copied
/// stays), then indexed (<see cref="LibraryCopies"/>).
/// </summary>
public sealed class JobCopies(
    LibraryCopies copies,
    ScanCoordinator scans,
    PartialItems partials,
    SpaceQuotas quotas,
    IOptionsMonitor<SfeOptions> options,
    ILogger<FileJobs> logger
)
{
    internal async Task<FileJobItem> CopyAsync(JobRun job, JobItem item, CancellationToken cancellationToken)
    {
        var needed = JobPaths.SizeOf(item.Source);
        if (NoRoom(item, needed) is { } noRoom)
            return noRoom;
        if (await quotas.RefusalAsync(item.Destination, needed, null, cancellationToken) is { } full)
            return OverQuota(item, full);
        // Written as name.sfe-partial, listed at once with its progress, renamed when whole.
        var folder = Path.GetDirectoryName(item.Destination)!;
        var partial = PartialItems.FreeName(folder, Path.GetFileName(item.Destination));
        using var hold = scans.TryBeginOperation(partial, item.Destination);
        if (hold is null)
            return LibraryClashes.ScanRunning(item.Path);
        var copy = new FolderCopy(item.Source, item.SourcePath, partial, []);
        job.Partials.Add(partial);
        var destination = await WriteAsync(job, item, copy, needed, cancellationToken);

        quotas.Wrote(destination, needed);
        var destinationPath = LibraryClashes.Join(JobPaths.Parent(item.DestinationPath), Path.GetFileName(destination));
        await IndexCopyAsync(
            job,
            item with
            {
                Destination = destination,
                DestinationPath = destinationPath,
            },
            cancellationToken
        );
        logger.LogInformation("{Account} copied {Path} to {Target}", job.Actor.Name, item.SourcePath, destinationPath);
        return new FileJobItem(
            item.Path,
            destinationPath,
            FileOperationStatus.Done,
            copy.Skipped.Count == 0
                ? null
                : $"Left out: {string.Join(", ", copy.Skipped.Take(5))}{JobMessages.More(copy.Skipped.Count, 5)} "
                    + "(links, or folders you may not see)."
        );
    }

    /// <summary>
    /// Writes the copy into its partial file or folder (<c>copy.Destination</c>), its progress told to open listings,
    /// then gives it its name; the result is where it went. Cancelled or failed: nothing half copied stays.
    /// </summary>
    private async Task<string> WriteAsync(
        JobRun job,
        JobItem item,
        FolderCopy copy,
        long needed,
        CancellationToken cancellationToken
    )
    {
        var partial = copy.Destination;
        try
        {
            partials.Writes(
                job,
                PartialItems.Create(partial, item.IsFolder),
                Path.GetFileName(item.Destination),
                needed
            );
            if (item.IsFolder)
                await copies.FolderAsync(job, copy, cancellationToken);
            else
                await LibraryCopies.FileAsync(job, item.Source, partial, cancellationToken);
            return PartialItems.Place(partial, item.Destination, item.IsFolder);
        }
        catch
        {
            // Cancelled or failed: nothing half copied stays.
            partials.Remove(partial);
            throw;
        }
        finally
        {
            PartialItems.Wrote(job);
        }
    }

    /// <summary>The item refused when <paramref name="needed"/> bytes would leave less than the margin.</summary>
    private FileJobItem? NoRoom(JobItem item, long needed)
    {
        var margin = JobPaths.Margin(options.CurrentValue);
        if (DiskSpace.FreeBytes(Path.GetDirectoryName(item.Destination)!) is not { } free || free - needed >= margin)
            return null;
        return new FileJobItem(
            item.Path,
            null,
            FileOperationStatus.Failed,
            $"“{JobPaths.Base(item.Path)}” was not copied: the drive would keep less than "
                + $"{margin / 1024 / 1024:N0} MB free."
        );
    }

    /// <summary>The item refused by the storage limit of the home folder it would go to.</summary>
    internal static FileJobItem OverQuota(JobItem item, QuotaRefusal refusal) =>
        new(item.Path, null, FileOperationStatus.Failed, refusal.Message($"“{JobPaths.Base(item.Path)}”"));

    /// <summary>
    /// The copy indexed (a file now, a folder by a scan), with previews and, when asked, the originals' tags; a failure
    /// leaves it to the next scan.
    /// </summary>
    private async Task IndexCopyAsync(JobRun job, JobItem copy, CancellationToken cancellationToken)
    {
        try
        {
            await copies.AfterAsync(job, copy, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The copy of {Path} could not be indexed: the next scan does", copy.SourcePath);
        }
    }
}
