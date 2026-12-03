using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.RunFiles;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Transfers.Jobs;

namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>
/// Runs a library's sync jobs in the background (agents/docs/features/sync-jobs.md): one run of a job at a time, each
/// one run of the task history (<see cref="BackgroundTaskKind.Sync"/>), followed through <see cref="Status"/> while
/// it runs; its end recorded on the job (<see cref="SyncJobStore.RecordRunAsync"/>), a dry run's next to its list
/// (<see cref="SyncFiles"/>).
/// </summary>
public sealed class SyncRunner(
    SyncRecords records,
    SyncJobStore jobs,
    SyncFiles files,
    TaskHistory history,
    IOptionsMonitor<SfeOptions> options,
    ILogger<SyncRunner> logger
) : IDisposable
{
    private readonly ConcurrentDictionary<int, SyncRunning> _running = new();
    private readonly CancellationTokenSource _shutdown = new();

    /// <summary>
    /// Starts a run of the job in the background; its first view, or null when the job runs already (the sides are
    /// then the caller's to dispose).
    /// </summary>
    public SyncRunView? Start(SyncStart start)
    {
        var id = start.Job.Id;
        start = start with
        {
            MaxFileMegabytes = start.Job.TargetConnectionId is null ? null : MaxFileMegabytes(),
            ListFile = files.DryRunList(id),
            DeletesFile = files.Deletes(id),
        };
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
        // A job of no board: it counts the bytes and carries the person's access for the file writer.
        var request = new FileJobRequest(FileJobKind.Copy, [], start.Job.TargetPath);
        var job = new JobRun(0, request, start.Actor, start.Access, cancellation) { Partials = start.Partials };
        var running = new SyncRunning(start, new SyncProgress(), job);
        if (!_running.TryAdd(start.Job.Id, running))
        {
            cancellation.Dispose();
            return null;
        }
        if (start.DryRun)
            SyncFiles.Delete(files.DryRunEnd(id));
        running.Completion = Task.Run(() => RunAsync(running), CancellationToken.None);
        return running.View();
    }

    /// <summary>The job's run going on; null when it doesn't run.</summary>
    public SyncRunView? Status(int jobId) => _running.TryGetValue(jobId, out var running) ? running.View() : null;

    /// <summary>Whether the job runs now.</summary>
    public bool IsRunning(int jobId) => _running.ContainsKey(jobId);

    /// <returns>false when the job wasn't running.</returns>
    public bool Cancel(int jobId)
    {
        if (!_running.TryGetValue(jobId, out var running))
            return false;
        try
        {
            running.Job.Cancellation.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false; // It ended meanwhile.
        }
    }

    /// <summary>The run's task; for tests.</summary>
    internal Task? Completion(int jobId) => _running.TryGetValue(jobId, out var running) ? running.Completion : null;

    /// <summary>Stops the runs going on (the server stops).</summary>
    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
    }

    private async Task RunAsync(SyncRunning running)
    {
        var start = running.Start;
        var run = history.Begin(BackgroundTaskKind.Sync, start.Job.Name, start.Trigger, start.ScheduleId);
        var end = new SyncEnd(TaskOutcome.Completed);
        await using (start.Source)
        await using (start.Target)
        {
            try
            {
                var walk = new SyncRun(start, records, running.Progress, running.Job, logger);
                var held = await walk.RunAsync(running.Job.Cancellation.Token);
                // Deletes held fail a real run: it did not do all it should.
                end = new SyncEnd(held is null || start.DryRun ? TaskOutcome.Completed : TaskOutcome.Failed, Held: held)
                {
                    Walked = true,
                };
            }
            catch (Exception error)
            {
                var (outcome, stopped) = await StoppedAsync(start, error);
                end = new SyncEnd(outcome, stopped);
            }
        }
        SyncFiles.Delete(start.DeletesFile!);
        await EndAsync(running, run, end);
    }

    /// <summary>How a run that stopped ended, and why in a sentence; an ended sign-in marks its connection.</summary>
    private async Task<(TaskOutcome, string?)> StoppedAsync(SyncStart start, Exception error)
    {
        switch (error)
        {
            case OperationCanceledException:
                return (TaskOutcome.Cancelled, null);
            case SyncStoppedException stopped:
                logger.LogWarning("The sync stopped: {Problem}", stopped.Message);
                return (TaskOutcome.Failed, stopped.Message);
            case RemoteStorageException { Kind: RemoteErrorKind.CredentialsEnded }:
                logger.LogWarning("The sync stopped: {Problem}", TransferRun.SignInMessage);
                await MarkSignInsAsync(start);
                return (TaskOutcome.Failed, TransferRun.SignInMessage);
            case RemoteStorageException failure:
                logger.LogWarning("The sync stopped: {Problem}", failure.Message);
                return (TaskOutcome.Failed, failure.Message);
            default:
                logger.LogError(error, "The sync job {Id} failed", start.Job.Id);
                return (TaskOutcome.Failed, "It stopped on an unexpected error: the run's log tells more.");
        }
    }

    private async Task MarkSignInsAsync(SyncStart start)
    {
        if (start.SignInEnded is not { } mark)
            return;
        var source = (start.Job.SourceConnectionId, start.Source);
        var target = (start.Job.TargetConnectionId, start.Target);
        foreach (var id in await TransferSignIns.EndedAsync(source, target, CancellationToken.None))
            await mark(id);
    }

    private async Task EndAsync(SyncRunning running, TaskHistory.Run run, SyncEnd end)
    {
        var start = running.Start;
        var summary = SyncSummary.Of(start, running.Progress.Counts(), end);
        // A source found empty (deletes held) is not taken as the next run's measure.
        await TryRecordAsync(start, summary, end is { Walked: true, Held: null } ? running.Progress.Tally() : null);
        await run.CompleteAsync(end.Outcome, summary);
        _running.TryRemove(start.Job.Id, out _);
        running.Job.Cancellation.Dispose();
    }

    /// <summary>
    /// The run's end recorded (<see cref="RecordAsync"/>); a failure is only logged, the run ends all the same.
    /// </summary>
    private async Task TryRecordAsync(SyncStart start, string summary, SyncTally? walked)
    {
        try
        {
            await RecordAsync(start, summary, walked);
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "The end of the sync job {Id}'s run could not be recorded", start.Job.Id);
        }
    }

    /// <summary>
    /// A run's end on its job, with the source's files when it walked all of it; a dry run's next to its list.
    /// </summary>
    private async Task RecordAsync(SyncStart start, string summary, SyncTally? walked)
    {
        if (start.DryRun)
        {
            await using var stream = SyncLines.Create(files.DryRunEnd(start.Job.Id));
            var ended = new SyncDryRunEnd(DateTimeOffset.Now, summary);
            await System.Text.Json.JsonSerializer.SerializeAsync(stream, ended, SyncLines.Json);
            return;
        }
        var sourceFiles = walked is { SourceIncomplete: false } tally ? tally.SourceFiles : (long?)null;
        await jobs.RecordRunAsync(start.Job.Id, summary, sourceFiles, CancellationToken.None);
    }

    private int? MaxFileMegabytes() =>
        options.CurrentValue.Files.Uploads.MaxFileSizeMegabytes is > 0 and var max ? max : null;
}
