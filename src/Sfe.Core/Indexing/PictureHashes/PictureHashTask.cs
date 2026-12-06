using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Indexing.PictureHashes;

/// <summary>
/// The "Hash pictures" background task: hashes the pictures not hashed yet (indexed before 2.1, new or changed since,
/// or hashed by an older <see cref="PictureHash.Version"/>), in batches, one thumbnail at a time, in the background
/// (agents/docs/features/similar-pictures.md). It starts by itself when a library starts and after each scan when
/// pictures are due (<see cref="StartWhenDueAsync"/>). Stopped, it starts again where it was: the pictures hashed are
/// no longer due.
/// </summary>
public sealed class PictureHashTask(PictureHashBackfill backfill, TaskHistory history, ILogger<PictureHashTask> logger)
    : IDisposable
{
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private CancellationTokenSource? _current;
    private PictureHashStatus _status = new(false, 0, 0, null);

    /// <summary>The run going on; for tests.</summary>
    internal Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>The run going on, or the last one.</summary>
    public PictureHashStatus Status
    {
        get
        {
            lock (_gate)
                return _status;
        }
    }

    /// <summary>Starts hashing the pictures that are due.</summary>
    /// <returns>false when a run is going on already.</returns>
    public bool TryStart(TaskTrigger trigger = TaskTrigger.Manual, int? scheduleId = null)
    {
        lock (_gate)
        {
            if (_status.Running)
                return false;
            _status = new PictureHashStatus(true, 0, 0, DateTimeOffset.Now);
            _current?.Dispose();
            _current = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
            var token = _current.Token;
            Completion = Task.Run(() => RunAsync(trigger, scheduleId, token), CancellationToken.None);
            return true;
        }
    }

    /// <summary>Stops the run going on; the hashes it made are kept.</summary>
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
    /// Starts a run by itself when pictures are due and hashes can be made (thumbnails on, ffmpeg found): after an
    /// update to 2.1 (every picture indexed before), after a scan that found new or changed pictures, or when
    /// <see cref="PictureHash.Version"/> was raised.
    /// </summary>
    public async Task StartWhenDueAsync(CancellationToken cancellationToken)
    {
        if (!Status.Running && backfill.CanHash && await backfill.AnyDueAsync(cancellationToken))
            TryStart(TaskTrigger.Automatic);
    }

    private async Task RunAsync(TaskTrigger trigger, int? scheduleId, CancellationToken cancellationToken)
    {
        // From here on, what the run logs goes into its log.
        var run = history.Begin(BackgroundTaskKind.PictureHashes, null, trigger, scheduleId);
        var outcome = TaskOutcome.Completed;
        string summary;
        try
        {
            await HashAllAsync(cancellationToken);
            summary = Summary("done");
        }
        catch (OperationCanceledException)
        {
            outcome = _shutdown.IsCancellationRequested ? TaskOutcome.Interrupted : TaskOutcome.Cancelled;
            summary = Summary("done before it was stopped");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Hashing pictures failed");
            outcome = TaskOutcome.Failed;
            summary = ex.Message;
        }

        lock (_gate)
            _status = _status with { Running = false };
        logger.LogInformation("Hashing pictures: {Summary}", summary);
        await run.CompleteAsync(outcome, summary);
    }

    private async Task HashAllAsync(CancellationToken cancellationToken)
    {
        var total = await backfill.CountDueAsync(cancellationToken);
        lock (_gate)
            _status = _status with { Total = total };
        logger.LogInformation("Hashing {Total} pictures", total);
        await foreach (var batch in backfill.BatchesAsync(cancellationToken))
        {
            // Thumbnails turned off (or ffmpeg gone) meanwhile: what is left stays due.
            if (!backfill.CanHash)
            {
                throw new InvalidOperationException(
                    "Thumbnails are turned off or ffmpeg can't be found, so no fingerprint can be made."
                );
            }
            var hashed = await backfill.HashAsync(batch, cancellationToken);
            lock (_gate)
                _status = _status with { Hashed = _status.Hashed + hashed };
        }
    }

    private string Summary(string what)
    {
        var status = Status;
        return $"{status.Hashed:N0} of {status.Total:N0} pictures {what}";
    }

    /// <summary>Stops the run going on, at the server's shutdown.</summary>
    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
        _current?.Dispose();
    }
}
