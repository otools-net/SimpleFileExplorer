using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Writes the server's log every <see cref="FlushInterval"/> (and once more when the server stops), and forgets its
/// old entries every <see cref="PurgeInterval"/>. Until the update of an install is confirmed nothing goes to the
/// database: the entries wait in memory, the daily files still get them.
/// </summary>
public sealed class AuditLogWorker(AuditLogService log, MigrationCoordinator migration, ILogger<AuditLogWorker> logger)
    : BackgroundService
{
    /// <summary>How often the queued entries are written.</summary>
    public static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(2);

    /// <summary>How often entries past their retention are deleted.</summary>
    public static readonly TimeSpan PurgeInterval = TimeSpan.FromHours(1);

    private DateTime _nextPurge;

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _nextPurge = DateTime.UtcNow;
        using var timer = new PeriodicTimer(FlushInterval);
        try
        {
            do
            {
                await TryWriteAsync(stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    /// <summary>One round, its failure logged: the next round tries again.</summary>
    private async Task TryWriteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await WriteAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Cannot write the server's log");
        }
    }

    /// <summary>
    /// The entries written (to the database once the update allows), the old ones forgotten when due.
    /// </summary>
    private async Task WriteAsync(CancellationToken stoppingToken)
    {
        var database = !migration.IsBlocking;
        await log.FlushAsync(database, stoppingToken);
        if (database && DateTime.UtcNow >= _nextPurge)
        {
            _nextPurge = DateTime.UtcNow + PurgeInterval;
            await log.PurgeAsync(stoppingToken);
        }
    }

    /// <inheritdoc/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await TryFlushLastAsync(cancellationToken);
    }

    /// <summary>The last entries written as the server stops; a failure is only logged.</summary>
    private async Task TryFlushLastAsync(CancellationToken cancellationToken)
    {
        try
        {
            await log.FlushAsync(!migration.IsBlocking, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot write the last entries of the server's log");
        }
    }
}
