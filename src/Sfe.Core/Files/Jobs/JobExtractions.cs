using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Extraction;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// The extractions of the library's file jobs (<see cref="FileJobs"/>, agents/docs/features/archive-extraction.md):
/// the archive checked, extracted into a partial folder of the target (the free space kept), then given its place
/// (<see cref="ExtractedPlacing"/>). Cancelled or failed (a wrong password, the disk full): the partial folder goes,
/// nothing half written stays.
/// </summary>
public sealed class JobExtractions(
    LibraryPaths paths,
    IndexPathLength pathLength,
    ScanCoordinator scans,
    PartialItems partials,
    ExtractedPlacing placing,
    SpaceQuotas quotas,
    IOptionsMonitor<SfeOptions> options,
    ILogger<FileJobs> logger
)
{
    /// <summary>
    /// Extracts the archive <paramref name="path"/> (its entries chosen, or all) into a partial folder of the target,
    /// then gives what came out its place: the new folder (named after the archive, or after its one top folder), or
    /// each top item in the target with the clash questions.
    /// </summary>
    internal async Task<FileJobItem> ExtractAsync(
        JobRun job,
        string path,
        JobTarget target,
        CancellationToken cancellationToken
    )
    {
        var (archive, refusal) = await ArchiveToExtractAsync(job, path, target.Path);
        if (archive is null)
            return refusal!;

        var stem = StemOf(archive.Name);
        partials.RemoveLeftovers(job, target.Full);
        var partial = PartialItems.FreeName(target.Full, stem);
        using var hold = scans.TryBeginOperation(partial);
        if (hold is null)
            return LibraryClashes.ScanRunning(path);
        job.Partials.Add(partial);

        var run = new ExtractionRun(job, path, archive, partial, stem, target.Path, target.Full);
        var (extracted, failure) = await ExtractIntoPartialAsync(run, cancellationToken);
        if (extracted is null)
            return failure!;

        // What came out takes its place (the files are whole); a cancel while a clash is asked leaves the rest out.
        var placed = new List<(string Full, bool IsFolder)>();
        var (newPath, skipped, scanRunning) = await placing.PlaceAsync(run, placed, cancellationToken);
        if (scanRunning is not null)
            return scanRunning;

        await placing.IndexAsync(run, placed);
        logger.LogInformation(
            "{Account} extracted {Path} to {Target}: {Files} files, {Folders} folders, {LeftOut} left out",
            job.Actor.Name,
            archive.SourcePath,
            newPath ?? target.Path,
            extracted.Files,
            extracted.Folders,
            extracted.LeftOutCount
        );
        return new FileJobItem(path, newPath, FileOperationStatus.Done, JobMessages.Extracted(extracted, skipped));
    }

    /// <summary>
    /// The archive at <paramref name="path"/> when it may be extracted into <paramref name="targetPath"/>; else why
    /// not (not found, not allowed, not an archive).
    /// </summary>
    private async Task<(ArchiveToExtract? Archive, FileJobItem? Refusal)> ArchiveToExtractAsync(
        JobRun job,
        string path,
        string targetPath
    )
    {
        if (
            LibraryPaths.NormalizeRelative(path) is not { Length: > 0 }
            || !paths.TryResolve(path, out var source)
            || paths.ToRelative(source) is not { Length: > 0 } sourcePath
            || !File.Exists(source)
            || job.Access.IsProtected(source)
            || !await job.Access.MayAsync(sourcePath, Rights.Browse)
        )
        {
            return (null, new FileJobItem(path, null, FileOperationStatus.NotFound, "It was not found."));
        }

        var name = Path.GetFileName(source);
        // An archive's content is the file's content: it is opened (view, download) and written where one may extract.
        if (
            !await job.Access.MayAsync(sourcePath, Rights.ViewFiles)
            || !await job.Access.MayAsync(sourcePath, Rights.Download)
            || !await job.Access.MayAsync(targetPath, Rights.ExtractFiles)
        )
        {
            var forbidden = $"You may not extract “{name}” there.";
            return (null, new FileJobItem(path, null, FileOperationStatus.Forbidden, forbidden));
        }

        if (ArchiveFormats.Detect(source) is not { } format)
        {
            var invalid = $"“{name}” is not an archive SFE extracts (zip, 7z, rar, tar, gz, bz2, xz).";
            return (null, new FileJobItem(path, null, FileOperationStatus.Invalid, invalid));
        }

        return (new ArchiveToExtract(source, sourcePath, name, format), null);
    }

    /// <summary>
    /// Extracts the archive into the run's partial folder; when the archive refuses (a password, a failure), the
    /// partial folder goes and the result says why. The disk's errors and a cancel throw (the partial folder gone).
    /// </summary>
    private async Task<(ExtractResult? Extracted, FileJobItem? Failure)> ExtractIntoPartialAsync(
        ExtractionRun run,
        CancellationToken cancellationToken
    )
    {
        var (job, archive) = (run.Job, run.Archive);
        var settings = options.CurrentValue;
        try
        {
            Directory.CreateDirectory(run.Partial);
            partials.Writes(job, run.Partial, run.Stem, JobPaths.SizeOf(archive.Source));
            var maxFullPath = await pathLength.LimitAsync(cancellationToken);
            var room = await quotas.RoomAtAsync(run.Partial, cancellationToken);
            var request = new ExtractRequest(
                archive.Source,
                archive.Format,
                job.Password,
                run.Partial,
                job.Request.Entries,
                LimitsOf(settings, maxFullPath)
            )
            {
                Reserve = Both(
                    FreeSpaceCheck(run.Partial, archive.Name, JobPaths.Margin(settings)),
                    QuotaCheck(room, archive.Name)
                ),
                Read = job.SetBytes,
            };
            return (ArchiveExtractor.Extract(request, cancellationToken), null);
        }
        catch (Exception ex)
        {
            partials.RemoveFolder(run.Partial);
            if (ex is not ArchiveException archiveError)
                throw;
            return (null, ExtractFailure(run, archiveError));
        }
        finally
        {
            PartialItems.Wrote(job);
        }
    }

    private static ExtractLimits LimitsOf(SfeOptions settings, int? maxFullPath)
    {
        var archives = settings.Files.Archives;
        return new ExtractLimits(
            archives.MaxDepth,
            archives.MaxEntries,
            archives.MaxCompressionRatio,
            settings.Files.PortableNames,
            maxFullPath,
            archives.MaxSevenZipListMegabytes * 1024L * 1024
        );
    }

    /// <summary>
    /// Told each file's size before it is written: the free space, read before each big file and every 64 MB of small
    /// ones, must keep <paramref name="margin"/> bytes.
    /// </summary>
    private static Action<long> FreeSpaceCheck(string partial, string name, long margin)
    {
        var unchecked_ = JobPaths.FreeSpaceStep; // the first file: read at once
        return size =>
        {
            unchecked_ += size;
            if (unchecked_ < JobPaths.FreeSpaceStep && size < JobPaths.FreeSpaceStep)
                return;
            unchecked_ = 0;
            if (DiskSpace.FreeBytes(partial) is { } free && free - size < margin)
            {
                throw new NoRoomException(
                    $"“{name}” was not extracted: the drive would keep less than {margin / 1024 / 1024:N0} MB free."
                );
            }
        };
    }

    /// <summary>
    /// Told each file's size before it is written: what is extracted together must fit in the room that the home
    /// folder's storage limit leaves (<paramref name="room"/>, read at the start; null where no limit holds).
    /// </summary>
    private static Action<long>? QuotaCheck((long Left, QuotaRoom Room)? room, string name)
    {
        if (room is not { } limit)
            return null;
        var extracted = 0L;
        return size =>
        {
            extracted += size;
            if (extracted <= limit.Left)
                return;
            var refusal = new QuotaRefusal(limit.Room.Home, limit.Room.LimitBytes, limit.Left);
            throw new NoRoomException(refusal.Message($"What “{name}” holds"));
        };
    }

    private static Action<long> Both(Action<long> first, Action<long>? second) =>
        second is null
            ? first
            : size =>
            {
                first(size);
                second(size);
            };

    /// <summary>What a refusal of the archive says: a password needed or wrong, or the archive's failure.</summary>
    private static FileJobItem ExtractFailure(ExtractionRun run, ArchiveException error)
    {
        var name = run.Archive.Name;
        if (error.NeedsPassword)
        {
            return new FileJobItem(
                run.Path,
                null,
                FileOperationStatus.NeedsPassword,
                string.IsNullOrEmpty(run.Job.Password)
                    ? $"“{name}” is protected by a password: extract it with its password."
                    : $"That password doesn't open “{name}”: nothing was extracted."
            );
        }

        return new FileJobItem(
            run.Path,
            null,
            FileOperationStatus.Failed,
            $"“{name}” could not be extracted: {JobMessages.Lower(error.Message)}"
        );
    }

    /// <summary>The archive's name without what makes it an archive: <c>trip.tar.gz</c> → <c>trip</c>.</summary>
    internal static string StemOf(string name)
    {
        foreach (var double_ in new[] { ".tar.gz", ".tar.bz2", ".tar.xz" })
        {
            if (name.EndsWith(double_, StringComparison.OrdinalIgnoreCase) && name.Length > double_.Length)
                return name[..^double_.Length];
        }

        var stem = Path.GetFileNameWithoutExtension(name);
        return stem.Length > 0 ? stem : name;
    }
}
