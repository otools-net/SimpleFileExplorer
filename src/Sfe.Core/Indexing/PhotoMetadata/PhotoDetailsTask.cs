using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// The "Read photo details" background task: reads the details of the pictures and videos indexed before SFE read
/// them (or by an older reader), in batches, one file at a time, in the background (agents/docs/features/
/// photo-details.md). Scans read new and changed files themselves; this task catches up with the rest. Stopped, it
/// starts again where it was: the files read are no longer due.
/// </summary>
public sealed class PhotoDetailsTask(
    PhotoDetailsBackfill backfill,
    TaskHistory history,
    ILogger<PhotoDetailsTask> logger
) : IDisposable
{
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private CancellationTokenSource? _current;
    private PhotoDetailsStatus _status = new(false, 0, 0, null);

    /// <summary>The run going on; for tests.</summary>
    internal Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>The run going on, or the last one.</summary>
    public PhotoDetailsStatus Status
    {
        get
        {
            lock (_gate)
                return _status;
        }
    }

    /// <summary>Starts reading the files that are due.</summary>
    /// <returns>false when a run is going on already.</returns>
    public bool TryStart(TaskTrigger trigger = TaskTrigger.Manual, int? scheduleId = null)
    {
        lock (_gate)
        {
            if (_status.Running)
                return false;
            _status = new PhotoDetailsStatus(true, 0, 0, DateTimeOffset.Now);
            _current?.Dispose();
            _current = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
            var token = _current.Token;
            Completion = Task.Run(() => RunAsync(trigger, scheduleId, token), CancellationToken.None);
            return true;
        }
    }

    /// <summary>Stops the run going on; what it read is kept.</summary>
    /// <returns>false when none runs.</returns>
    public bool Cancel()
    {
        lock (_gate)
        {
            if (!_status.Running)
                return false;
            _current?.Cancel();
            return true;
        }
    }

    /// <summary>
    /// Starts a run by itself when files are due: after an update to 2.1 (every picture and video indexed before), or
    /// one the reader learnt to read better; at most once per start of the library.
    /// </summary>
    public async Task StartWhenDueAsync(CancellationToken cancellationToken)
    {
        if (await backfill.AnyDueAsync(cancellationToken))
            TryStart(TaskTrigger.Automatic);
    }

    private async Task RunAsync(TaskTrigger trigger, int? scheduleId, CancellationToken cancellationToken)
    {
        // From here on, what the run logs goes into its log.
        var run = history.Begin(BackgroundTaskKind.PhotoDetails, null, trigger, scheduleId);
        var outcome = TaskOutcome.Completed;
        string summary;
        try
        {
            await ReadAllAsync(cancellationToken);
            summary = Summary("read");
        }
        catch (OperationCanceledException)
        {
            outcome = _shutdown.IsCancellationRequested ? TaskOutcome.Interrupted : TaskOutcome.Cancelled;
            summary = Summary("read before it was stopped");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Reading photo details failed");
            outcome = TaskOutcome.Failed;
            summary = ex.Message;
        }

        lock (_gate)
            _status = _status with { Running = false };
        logger.LogInformation("Reading photo details: {Summary}", summary);
        await run.CompleteAsync(outcome, summary);
    }

    private async Task ReadAllAsync(CancellationToken cancellationToken)
    {
        var total = await backfill.CountDueAsync(cancellationToken);
        lock (_gate)
            _status = _status with { Total = total };
        logger.LogInformation("Reading the photo details of {Total} pictures and videos", total);
        await foreach (var batch in backfill.BatchesAsync(cancellationToken))
        {
            var read = await backfill.ReadAsync(batch, cancellationToken);
            lock (_gate)
                _status = _status with { Read = _status.Read + read };
        }
    }

    private string Summary(string what)
    {
        var status = Status;
        return $"{status.Read:N0} of {status.Total:N0} photos and videos {what}";
    }

    /// <summary>Stops the run going on, at the server's shutdown.</summary>
    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
        _current?.Dispose();
    }
}
