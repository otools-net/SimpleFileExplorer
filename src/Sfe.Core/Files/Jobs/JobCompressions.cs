using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression.Catalogs;
using Otools.Net.Sfe.Core.Files.Compression.Writing;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// The compressions of the library's file jobs (<see cref="FileJobs"/>, agents/docs/features/compression.md): the
/// request's items into one zip in the target, through the walk of the downloads (<see cref="Archives"/>: links never
/// followed, what the person may not see left out) into SFE's writer (the level asked, a password), one compression at
/// a time on the server. Written into a partial file, then given its name (<see cref="ZipPlacing"/>); cancelled or
/// failed, the partial file goes.
/// </summary>
public sealed class JobCompressions(
    ScanCoordinator scans,
    PartialItems partials,
    ZipPlacing placing,
    IOptionsMonitor<SfeOptions> options,
    ILogger<FileJobs> logger,
    Archives archives,
    ArchiveBuildGate gates,
    SpaceQuotas quotas
)
{
    private const int CopyBuffer = 1 << 20;

    /// <summary>The job's one item: the zip made, or why not (a failure of the disk among them).</summary>
    internal async Task<FileJobItem> RunAsync(JobRun job, JobTarget target, CancellationToken cancellationToken)
    {
        try
        {
            return await CompressAsync(job, target, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "{Account} could not compress into {Target}", job.Actor.Name, target.Path);
            var paths = job.Request.Paths;
            return new FileJobItem(
                paths.Count == 1 ? paths[0] : target.Path,
                null,
                FileOperationStatus.Failed,
                ex is NoRoomException
                    ? ex.Message
                    : FileOperations.DiskFailure(ex, "The zip could not be written").Message
            );
        }
    }

    private async Task<FileJobItem> CompressAsync(JobRun job, JobTarget target, CancellationToken cancellationToken)
    {
        var (run, refusal) = await CompressionAsync(job, target, cancellationToken);
        if (run is null)
            return refusal!;

        // One compression at a time on the server: the others wait their turn (the panel shows them running).
        var gate = gates.Compressions(run.Settings.Files.Archives.CompressJobs);
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await CompressIntoTargetAsync(run, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// The compression the job asks, when it may run: the items planned (what the person may not see left out), the
    /// zip's name and level, the free space left after it; else why not.
    /// </summary>
    private async Task<(CompressionRun? Run, FileJobItem? Refusal)> CompressionAsync(
        JobRun job,
        JobTarget target,
        CancellationToken cancellationToken
    )
    {
        var request = job.Request;
        var label = request.Paths.Count == 1 ? request.Paths[0] : target.Path;
        if (
            !await job.Access.MayAsync(target.Path, Rights.CompressFiles)
            || await job.Access.ArchiveAccessAsync() is not { } access
        )
        {
            var forbidden = "You may not compress into this folder.";
            return (null, new FileJobItem(label, null, FileOperationStatus.Forbidden, forbidden));
        }

        var plan = archives.Plan(request.Paths.Distinct(StringComparer.Ordinal).ToList(), access);
        if (plan.Plan is not { } chosen)
            return (null, new FileJobItem(label, null, plan.Status, plan.Message));

        var name = ZipNameOf(request, chosen);
        var settings = options.CurrentValue;
        if (FileNames.Check(name, settings.Files.PortableNames) is { } refused)
            return (null, new FileJobItem(label, null, FileOperationStatus.Invalid, refused));
        var level = Math.Clamp(request.Level, 0, 9);

        // The index's sizes: an upper bound of the zip (files already compressed are stored, the rest shrinks).
        var margin = JobPaths.Margin(settings);
        var bound = await archives.IndexedSizeAsync(chosen, cancellationToken);
        if (DiskSpace.FreeBytes(target.Full) is { } free && free - bound < margin)
        {
            var noRoom = $"“{name}” was not made: the drive would keep less than {margin / 1024 / 1024:N0} MB free.";
            return (null, new FileJobItem(label, null, FileOperationStatus.Failed, noRoom));
        }
        if (await quotas.RefusalAsync(Path.Join(target.Full, name), bound, null, cancellationToken) is { } full)
            return (null, new FileJobItem(label, null, FileOperationStatus.Failed, full.Message($"“{name}”")));

        return (
            new CompressionRun(job, label, chosen, access, name, level, target.Path, target.Full, margin, settings),
            null
        );
    }

    /// <summary>The zip's name: the one asked, or the plan's; <c>.zip</c> added when missing.</summary>
    private static string ZipNameOf(FileJobRequest request, ArchivePlan chosen)
    {
        var name = string.IsNullOrWhiteSpace(request.Name) ? chosen.FileName : request.Name.Trim();
        return name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? name : name + ".zip";
    }

    /// <summary>
    /// Writes the zip into a partial file, then gives it its name (a clash asked), indexes it and says what went in.
    /// </summary>
    private async Task<FileJobItem> CompressIntoTargetAsync(CompressionRun run, CancellationToken cancellationToken)
    {
        var job = run.Job;
        partials.RemoveLeftovers(job, run.TargetFull);
        var partial = PartialItems.FreeName(run.TargetFull, run.Name);
        using var hold = scans.TryBeginOperation(partial);
        if (hold is null)
            return LibraryClashes.ScanRunning(run.Label);
        job.Partials.Add(partial);
        var (summary, zipLength) = await WriteZipAsync(run, partial, cancellationToken);

        var (destination, refusal) = await placing.PlaceAsync(run, partial, cancellationToken);
        if (destination is null)
            return refusal!;
        await placing.IndexAsync(run, destination);
        var newPath = LibraryClashes.Join(run.TargetPath, Path.GetFileName(destination));
        logger.LogInformation(
            "{Account} compressed {Count} items into {Path}: {Files} files, {Bytes} bytes into {Zip} (level "
                + "{Level}{Encrypted})",
            job.Actor.Name,
            run.Plan.Items.Count,
            newPath,
            summary.Files,
            summary.Bytes,
            zipLength,
            run.Level,
            job.Password is null ? "" : ", encrypted"
        );
        return new FileJobItem(
            run.Label,
            newPath,
            FileOperationStatus.Done,
            JobMessages.Compressed(summary, zipLength, job.Password is not null)
        );
    }

    /// <summary>
    /// The items compressed into <paramref name="partial"/> (SFE's writer: the level asked, a password); cancelled or
    /// failed, the partial file goes.
    /// </summary>
    private async Task<(ArchiveSummary Summary, long ZipLength)> WriteZipAsync(
        CompressionRun run,
        string partial,
        CancellationToken cancellationToken
    )
    {
        var job = run.Job;
        try
        {
            await using var file = new FileStream(
                partial,
                FileMode.CreateNew,
                FileAccess.ReadWrite,
                FileShare.None,
                CopyBuffer
            );
            await using var writer = new ZipWriter(file, job.Password);
            partials.Writes(job, partial, run.Name, job.BytesTotal);
            var summary = await archives.CompressAsync(
                run.Plan,
                writer,
                new CompressOptions(
                    run.Level,
                    job.Request.SkipCompressed,
                    LibraryPaths.RealPath(partial),
                    Read: count => job.AddBytes(count),
                    Written: SpaceWhileWriting(run)
                ),
                run.Access,
                cancellationToken
            );
            writer.Finish();
            return (summary, file.Length);
        }
        catch
        {
            partials.RemoveFile(partial);
            throw;
        }
        finally
        {
            PartialItems.Wrote(job);
        }
    }

    /// <summary>Told the zip's length as it grows: the free space, read every 64 MB, must keep the margin.</summary>
    private static Action<long> SpaceWhileWriting(CompressionRun run)
    {
        var checkedAt = 0L;
        return length =>
        {
            if (length - checkedAt < JobPaths.FreeSpaceStep)
                return;
            checkedAt = length;
            if (DiskSpace.FreeBytes(run.TargetFull) is { } left && left < run.Margin)
            {
                throw new NoRoomException(
                    $"“{run.Name}” was not made: the drive would keep less than {run.Margin / 1024 / 1024:N0} MB "
                        + $"free."
                );
            }
        };
    }
}
