using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// Whether the server can take visitors (<c>/health/ready</c>): its accounts database answers. An install waiting for
/// its update, or whose databases belong to a later version, is <see cref="HealthStatus.Degraded"/> (still 200):
/// only its update page works, and the administrator must be able to reach that page through the probe's proxy or
/// load balancer. The answer is kept a few seconds, so that strangers calling the route don't reach the database at
/// each call.
/// </summary>
public sealed class ReadinessCheck(
    MigrationCoordinator migration,
    IDbContextFactory<AccessDbContext> accounts,
    TimeProvider clock,
    ILogger<ReadinessCheck> logger
) : IHealthCheck
{
    /// <summary>How long an answer is kept.</summary>
    public static readonly TimeSpan Life = TimeSpan.FromSeconds(5);

    /// <summary>How long the database may take to answer.</summary>
    private static readonly TimeSpan DatabaseWait = TimeSpan.FromSeconds(3);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private (HealthCheckResult Result, DateTimeOffset At)? _last;

    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (Kept() is { } kept)
            return kept;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (Kept() is { } meanwhile)
                return meanwhile;
            var result = await CheckNowAsync(cancellationToken);
            _last = (result, clock.GetUtcNow());
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    private HealthCheckResult? Kept() => _last is { } last && clock.GetUtcNow() - last.At < Life ? last.Result : null;

    private async Task<HealthCheckResult> CheckNowAsync(CancellationToken cancellationToken)
    {
        await migration.RetryIfUnavailableAsync(cancellationToken);
        if (migration.Status == MigrationStatus.Unavailable || !await DatabaseAnswersAsync(cancellationToken))
            return HealthCheckResult.Unhealthy();
        return migration.IsBlocking ? HealthCheckResult.Degraded() : HealthCheckResult.Healthy();
    }

    private async Task<bool> DatabaseAnswersAsync(CancellationToken cancellationToken)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wait.CancelAfter(DatabaseWait);
        try
        {
            await using var db = await accounts.CreateDbContextAsync(wait.Token);
            if (await db.Database.CanConnectAsync(wait.Token))
                return true;
        }
        catch (Exception ex) when (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // Too slow: told below.
        }

        logger.LogWarning("Not ready: the accounts database does not answer");
        return false;
    }
}
