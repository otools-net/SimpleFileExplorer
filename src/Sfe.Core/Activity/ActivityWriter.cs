using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Activity;

/// <summary>
/// Writes what <see cref="ActivityRecorder"/> queued, grouped (<see cref="ActivityGroups"/>): new lines inserted and
/// open ones grown in one round per batch, from the library's worker (<see cref="RunAsync"/>) or a test
/// (<see cref="WriteAsync"/>), never from the flow of a file operation.
/// </summary>
public sealed class ActivityWriter(
    ActivityRecorder recorder,
    IDbContextFactory<SfeDbContext> dbFactory,
    ILogger<ActivityWriter> logger
)
{
    /// <summary>How long a line stays open to grouping after its last news.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    /// <summary>How long the loop waits after news for more to write with it.</summary>
    private static readonly TimeSpan Batch = TimeSpan.FromSeconds(1);

    private readonly ActivityGroups _groups = new(Window);
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Writes what comes until <paramref name="stoppingToken"/>.</summary>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await recorder.Queued.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(Batch, stoppingToken);
                await TryWriteAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // What waits is written once more, quickly, as the space stops.
            await TryWriteAsync(CancellationToken.None);
        }
    }

    /// <summary>Writes what waits now.</summary>
    public async Task WriteAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var touched = new List<ActivityEntry>();
            while (recorder.Queued.TryRead(out var news))
            {
                var row = _groups.Add(news);
                if (!touched.Contains(row))
                    touched.Add(row);
            }
            if (touched.Count == 0)
                return;
            try
            {
                await SaveAsync(touched, cancellationToken);
            }
            catch
            {
                // What the table holds is unknown now: new lines start from the next news.
                _groups.Clear();
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task TryWriteAsync(CancellationToken cancellationToken)
    {
        try
        {
            await WriteAsync(cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning(error, "The activity could not be written");
        }
    }

    /// <summary>
    /// New lines inserted together; grown ones updated (count, names, time only: a folder moved meanwhile keeps its
    /// new path). A grown line gone from the table (pruned) is written again as a new one.
    /// </summary>
    private async Task SaveAsync(List<ActivityEntry> touched, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var row in touched.Where(r => r.Id != 0))
        {
            var updated = await db
                .ActivityEntries.Where(a => a.Id == row.Id)
                .ExecuteUpdateAsync(
                    s =>
                        s.SetProperty(a => a.Count, row.Count)
                            .SetProperty(a => a.Names, row.Names)
                            .SetProperty(a => a.At, row.At),
                    cancellationToken
                );
            if (updated == 0)
                row.Id = 0;
        }
        db.ActivityEntries.AddRange(touched.Where(r => r.Id == 0));
        await db.SaveChangesAsync(cancellationToken);
    }
}
