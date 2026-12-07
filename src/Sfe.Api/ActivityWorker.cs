using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Keeps one library's activity (agents/docs/features/activity.md): writes what its operations queued
/// (<see cref="ActivityWriter"/>), takes the files its scans found folder by folder, and prunes the table every hour
/// (by age and count). One per library (<c>TenantHost</c>).
/// </summary>
public sealed class ActivityWorker(
    ActivityRecorder recorder,
    ActivityWriter writer,
    ActivityStore store,
    ScanCoordinator scans,
    ILogger<ActivityWorker> logger
) : BackgroundService
{
    /// <summary>How often the table is pruned.</summary>
    private static readonly TimeSpan PruneEvery = TimeSpan.FromHours(1);

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        scans.FilesFound += OnFound;
        try
        {
            await Task.WhenAll(writer.RunAsync(stoppingToken), PruneAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            scans.FilesFound -= OnFound;
        }
    }

    private void OnFound(NewFiles files)
    {
        foreach (var folder in files.Folders)
            recorder.Found(folder.Folder, folder.Count, folder.Names);
    }

    private async Task PruneAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PruneEvery);
        do
        {
            try
            {
                if (await store.PruneAsync(stoppingToken) is var removed and > 0)
                    logger.LogInformation("Removed {Count} old lines of the activity", removed);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogWarning(error, "The activity could not be pruned");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
