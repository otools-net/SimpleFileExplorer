using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Indexing.PictureHashes;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Starts the "Hash pictures" task by itself (<see cref="PictureHashTask.StartWhenDueAsync"/>) once a library has
/// started, and after each scan: after the update to 2.1 it hashes the whole library's pictures in the background, then
/// the pictures each scan finds new or changed.
/// </summary>
public sealed class PictureHashWorker(PictureHashTask task, ScanCoordinator scans, ILogger<PictureHashWorker> logger)
    : BackgroundService
{
    /// <summary>Time left to the start-up's own work (scans, trickplay's first pass) before the task looks.</summary>
    private static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(2);

    private CancellationToken _stopping;

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stopping = stoppingToken;
        try
        {
            await Task.Delay(StartDelay, stoppingToken);
            scans.Ended += OnScanEnded;
            await StartWhenDueAsync();
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private void OnScanEnded() => _ = StartWhenDueAsync();

    private async Task StartWhenDueAsync()
    {
        try
        {
            await task.StartWhenDueAsync(_stopping);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // The index may be away (a database server down): the task can still be started by hand.
            logger.LogWarning(ex, "Could not tell whether pictures are left to hash");
        }
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        scans.Ended -= OnScanEnded;
        base.Dispose();
    }
}
