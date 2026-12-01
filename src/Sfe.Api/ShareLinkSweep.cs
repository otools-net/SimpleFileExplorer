using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Removes the rows of share links expired for a day (<see cref="ShareLinkStore.SweepAsync"/>), every hour: the table
/// holds the links of the last week at most (their longest life).
/// </summary>
internal sealed class ShareLinkSweep(ShareLinkStore links, ILogger<ShareLinkSweep> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await links.SweepAsync(stoppingToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // The database may be away (an update due, a server restarting): the next hour tries again.
                logger.LogWarning(error, "Could not remove the expired share links");
            }
        }
    }
}
