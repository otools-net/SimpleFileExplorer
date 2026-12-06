using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Starts the "Read photo details" task by itself once a library has started, when pictures or videos indexed before
/// SFE read their details are left (<see cref="PhotoDetailsTask.StartWhenDueAsync"/>): after the update to 2.1 it
/// reads the whole library's, in the background.
/// </summary>
public sealed class PhotoDetailsWorker(PhotoDetailsTask task, ILogger<PhotoDetailsWorker> logger) : BackgroundService
{
    /// <summary>Time left to the start-up's own work (scans, trickplay's first pass) before the task looks.</summary>
    private static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(2);

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartDelay, stoppingToken);
            await task.StartWhenDueAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // The index may be away (a database server down): the task can still be started by hand.
            logger.LogWarning(ex, "Could not tell whether photo details are left to read");
        }
    }
}
