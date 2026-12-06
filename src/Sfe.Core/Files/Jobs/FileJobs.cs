using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.MovedPaths;
using Otools.Net.Sfe.Core.Files.Writing;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// Moves and copies (agents/docs/features/move-and-copy.md): each request is a background job with progress, cancel,
/// questions on name clashes and a final report, re-checking the person's rights at every item. Moves keep what SFE
/// knows by path (<see cref="PathMoves"/>, folder rules); copies never follow links, leave out what the person may not
/// see, are written as <c>name.sfe-partial</c> with their progress told to open listings
/// (<see cref="ItemsBeingWritten"/>), leave nothing half written when cancelled, and are indexed (a scan of a copied
/// folder). Each item's work is done by <see cref="FileTransfers"/>, <see cref="JobExtractions"/> and
/// <see cref="JobCompressions"/>.
/// </summary>
public sealed class FileJobs(
    LibraryPaths paths,
    JobBoard board,
    FileTransfers transfers,
    JobExtractions extractions,
    JobCompressions compressions,
    JobEndings endings,
    PartialItems partials,
    ILogger<FileJobs> logger
) : IDisposable
{
    private readonly CancellationTokenSource _shutdown = new();

    /// <summary>Files and folders being written before they take their names (<see cref="LibraryPaths"/>).</summary>
    public const string PartialSuffix = LibraryPaths.PartialSuffix;

    /// <summary>
    /// Starts a move, copy or extraction; the result is its first view. <paramref name="password"/>: the archive's,
    /// held by the job only while it runs (never in its view, its request or the log).
    /// </summary>
    public FileJobView Start(FileJobRequest request, FileActor actor, IFileJobAccess access, string? password = null)
    {
        var job = new JobRun(
            board.NextId(),
            request,
            actor,
            access,
            CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token)
        )
        {
            Password =
                request.Kind is FileJobKind.Extract or FileJobKind.Compress && !string.IsNullOrEmpty(password)
                    ? password
                    : null,
        };
        board.Add(job);
        job.Completion = Task.Run(() => RunAsync(job), CancellationToken.None);
        board.Prune();
        return job.View();
    }

    /// <summary>
    /// Starts a move or copy and waits for its end (the network drive's MOVE and COPY): its last view. Stopping the
    /// wait (<paramref name="cancellationToken"/>, a client gone) leaves the job running, as any other.
    /// </summary>
    public async Task<FileJobView> RunAsync(
        FileJobRequest request,
        FileActor actor,
        IFileJobAccess access,
        CancellationToken cancellationToken
    )
    {
        var started = Start(request, actor, access);
        if (board.Completion(started.Id) is { } completion)
            await completion.WaitAsync(cancellationToken);
        return board.Find(started.Id) ?? started;
    }

    private async Task RunAsync(JobRun job)
    {
        var request = job.Request;
        var token = job.Cancellation.Token;
        try
        {
            if (TargetOf(job) is not { } target)
            {
                // Pinned as it is: the job is not marked finished (FileJobsTests).
                foreach (var path in request.Paths)
                {
                    var notFound = "The folder they would go to was not found.";
                    job.Report(new FileJobItem(path, null, FileOperationStatus.NotFound, notFound));
                }
                return;
            }
            if (request.Kind is FileJobKind.Copy or FileJobKind.Extract or FileJobKind.Compress)
            {
                job.BytesTotal = request.Paths.Sum(path =>
                    paths.TryResolve(path, out var full) ? JobPaths.SizeOf(full) : 0
                );
            }
            if (request.Kind == FileJobKind.Copy)
                partials.RemoveLeftovers(job, target.Full);
            if (request.Kind == FileJobKind.Compress)
                job.Report(await compressions.RunAsync(job, target, token));
            else
                await ItemsAsync(job, target, token);
            job.Finish(FileJobState.Completed);
        }
        catch (OperationCanceledException)
        {
            job.Finish(FileJobState.Cancelled);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The {Kind} job {Id} failed", request.Kind, job.Id);
            job.Finish(FileJobState.Completed);
        }
        finally
        {
            job.Password = null;
            endings.After(job);
        }
    }

    /// <summary>The job's target folder, when it is there and may be written; else null.</summary>
    private JobTarget? TargetOf(JobRun job)
    {
        if (
            LibraryPaths.NormalizeRelative(job.Request.Target) is not { } targetPath
            || !paths.TryResolve(targetPath, out var targetFull)
            || !Directory.Exists(targetFull)
            || job.Access.IsReadOnly(targetFull)
        )
        {
            return null;
        }
        return new JobTarget(paths.ToRelative(targetFull)!, targetFull);
    }

    /// <summary>Each item moved, copied or extracted in turn; a failure of the disk is that item's result.</summary>
    private async Task ItemsAsync(JobRun job, JobTarget target, CancellationToken cancellationToken)
    {
        var request = job.Request;
        foreach (var path in request.Paths.Distinct(StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            FileJobItem result;
            try
            {
                result = await job.BeginAsync(path)
                    ?? (
                        request.Kind == FileJobKind.Extract
                            ? await extractions.ExtractAsync(job, path, target, cancellationToken)
                            : await transfers.ItemAsync(job, path, target, cancellationToken)
                    );
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(
                    ex,
                    "{Account} could not {Kind} {Path} to {Target}",
                    job.Actor.Name,
                    request.Kind.ToString().ToLowerInvariant(),
                    path,
                    target.Path
                );
                var failure = FileTransfers.FailureOf(ex, path, request.Kind);
                result = new FileJobItem(path, null, FileOperationStatus.Failed, failure);
            }
            job.Report(result);
        }
    }

    /// <summary>Stops the running jobs (the server is shutting down).</summary>
    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
    }
}
