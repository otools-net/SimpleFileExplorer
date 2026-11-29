using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Transfers;

namespace Otools.Net.Sfe.Core.Sync;

/// <summary>
/// Runs a library's sync jobs in the background (agents/docs/features/sync-jobs.md): one run of a job at a time, each
/// one run of the task history (<see cref="BackgroundTaskKind.Sync"/>), followed through <see cref="Status"/> while
/// it runs; its end recorded on the job (<see cref="SyncJobStore.RecordRunAsync"/>).
/// </summary>
public sealed class SyncRunner(
    SyncRecords records,
    SyncJobStore jobs,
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
        start = start with { MaxFileMegabytes = start.Job.TargetConnectionId is null ? null : MaxFileMegabytes() };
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
        running.Completion = Task.Run(() => RunAsync(running), CancellationToken.None);
        return running.View();
    }

    /// <summary>The job's run going on; null when it doesn't run.</summary>
    public SyncRunView? Status(int jobId) => _running.TryGetValue(jobId, out var running) ? running.View() : null;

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

    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
    }

    private async Task RunAsync(SyncRunning running)
    {
        var start = running.Start;
        var run = history.Begin(BackgroundTaskKind.Sync, start.Job.Name, TaskTrigger.Manual);
        var (outcome, stopped) = (TaskOutcome.Completed, (string?)null);
        await using (start.Source)
        await using (start.Target)
        {
            try
            {
                var walk = new SyncRun(start, records, running.Progress, running.Job, logger);
                await walk.RunAsync(running.Job.Cancellation.Token);
            }
            catch (Exception error)
            {
                (outcome, stopped) = await StoppedAsync(start, error);
            }
        }
        await EndAsync(running, run, outcome, stopped);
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

    private async Task EndAsync(SyncRunning running, TaskHistory.Run run, TaskOutcome outcome, string? stopped)
    {
        var start = running.Start;
        var summary = SyncSummary.Of(start, running.Progress.Counts(), outcome, stopped);
        try
        {
            await jobs.RecordRunAsync(start.Job.Id, summary, CancellationToken.None);
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "The end of the sync job {Id}'s run could not be recorded", start.Job.Id);
        }
        await run.CompleteAsync(outcome, summary);
        _running.TryRemove(start.Job.Id, out _);
        running.Job.Cancellation.Dispose();
    }

    private int? MaxFileMegabytes() =>
        options.CurrentValue.Files.Uploads.MaxFileSizeMegabytes is > 0 and var max ? max : null;
}
