using Otools.Net.Sfe.Core.Access.Quotas;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Counts the home folders of one library from its index when they are due (agents/docs/features/quotas.md): those
/// never counted or moved, those that SFE changed once the changes are quiet, all of them after a scan over them or
/// when an administrator asks. One folder at a time, one query each: a low priority job (one per library).
/// </summary>
public sealed class QuotaCountWorker(
    StorageQuotas quotas,
    SpaceQuotas space,
    TaskEndings endings,
    LibraryBrowser browser,
    ILogger<QuotaCountWorker> logger
) : BackgroundService
{
    /// <inheritdoc/>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        endings.Ended += OnEnded;
        browser.FolderChanged += OnFolderChanged;
        return base.StartAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        endings.Ended -= OnEnded;
        browser.FolderChanged -= OnFolderChanged;
        return base.StopAsync(cancellationToken);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (space.TenantId is not { } tenantId)
            return;
        var every = TimeSpan.FromTicks(
            Math.Clamp(quotas.Timings.Quiet.Ticks / 2, TimeSpan.TicksPerMillisecond * 50, TimeSpan.TicksPerSecond)
        );
        using var timer = new PeriodicTimer(every);
        try
        {
            do
            {
                await CountDueAsync(tenantId, stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    /// <summary>
    /// Counts the home folders due now; a failure is logged, and they are counted at the next change.
    /// </summary>
    private async Task CountDueAsync(int tenantId, CancellationToken stoppingToken)
    {
        try
        {
            foreach (var count in await quotas.DueAsync(tenantId, stoppingToken))
            {
                if (count.OnlyIfGone && space.Exists(count.Home))
                    continue;
                var bytes = await space.CountAsync(count.Home, stoppingToken);
                await quotas.CountedAsync(tenantId, count, bytes, stoppingToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The home folders' storage could not be counted");
        }
    }

    /// <summary>A scan ended: the home folders it went over are counted again (changes made outside SFE).</summary>
    private void OnEnded(TaskEnding ending)
    {
        if (ending.Run.Task == BackgroundTaskKind.Scan && space.TenantId is { } tenantId)
            quotas.Scanned(tenantId, ending.Run.Path ?? "");
    }

    /// <summary>SFE changed a folder (root-relative): the home folders it touches are counted again soon.</summary>
    private void OnFolderChanged(string folder)
    {
        if (space.TenantId is { } tenantId)
            quotas.Changed(tenantId, folder);
    }
}
