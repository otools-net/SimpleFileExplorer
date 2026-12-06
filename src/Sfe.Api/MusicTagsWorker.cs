using Otools.Net.Sfe.Core.Indexing.Music;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Starts the "Read music tags" task by itself once a library has started, when audio files indexed before SFE read
/// their tags are left (<see cref="MusicTagsTask.StartWhenDueAsync"/>): after the update to 2.1 it reads the whole
/// library's, in the background.
/// </summary>
public sealed class MusicTagsWorker(MusicTagsTask task, ILogger<MusicTagsWorker> logger) : BackgroundService
{
    /// <summary>
    /// Time left to the start-up's own work (scans, trickplay's first pass, the photo details' task) before the task
    /// looks.
    /// </summary>
    private static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(3);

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
            logger.LogWarning(ex, "Could not tell whether music tags are left to read");
        }
    }
}
