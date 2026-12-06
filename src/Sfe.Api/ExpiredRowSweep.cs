using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Every hour, the accounts' rows that outlived what they stand for: share links expired a day
/// (<see cref="ShareLinkStore.SweepAsync"/>), public shares ended or expired for 30 days
/// (<see cref="PublicShareStore.SweepAsync"/>), sessions unused for longer than the longest session plus a day
/// (<see cref="SessionRows.SweepAsync"/>).
/// </summary>
internal sealed class ExpiredRowSweep(
    ShareLinkStore links,
    PublicShareStore shares,
    SessionRows sessions,
    IOptionsMonitor<SecurityOptions> security,
    ILogger<ExpiredRowSweep> logger
) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await TrySweepAsync(stoppingToken);
    }

    /// <summary>
    /// One sweep; a failure is logged (the database may be away: an update due, a server restarting), and the next
    /// hour tries again.
    /// </summary>
    private async Task TrySweepAsync(CancellationToken stoppingToken)
    {
        try
        {
            await links.SweepAsync(stoppingToken);
            await shares.SweepAsync(stoppingToken);
            var days = Math.Max(1, security.CurrentValue.SessionDays) + 1;
            await sessions.SweepAsync(TimeSpan.FromDays(days), stoppingToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning(error, "Could not remove the expired share links, public shares and sessions");
        }
    }
}
