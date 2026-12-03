using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Sync.Jobs;

/// <summary>
/// A library's saved sync jobs (table <c>SyncJobs</c>, agents/docs/features/sync-jobs.md): saved, changed, deleted,
/// and the end of their runs recorded. Whether the places can be used is the caller's to check (the connections live
/// in the accounts' database); this checks the words.
/// </summary>
public sealed class SyncJobStore(IDbContextFactory<SfeDbContext> dbFactory)
{
    /// <summary>The most sync jobs a library keeps.</summary>
    public const int MaxJobs = 100;

    /// <summary>The jobs, by name (not tracked).</summary>
    public async Task<List<SyncJob>> ListAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.SyncJobs.AsNoTracking().OrderBy(j => j.Name).ThenBy(j => j.Id).ToListAsync(cancellationToken);
    }

    /// <summary>The job of that id (not tracked); null when there is none.</summary>
    public async Task<SyncJob?> GetAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.SyncJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    /// <summary>Saves a new job of <paramref name="ownerId"/>; its errors by field when they are wrong.</summary>
    public async Task<(SyncJob? Job, Dictionary<string, string[]>? Errors)> CreateAsync(
        SyncJobInput input,
        int ownerId,
        CancellationToken cancellationToken
    )
    {
        if (SyncJobChecks.Check(input) is { } errors)
            return (null, errors);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.SyncJobs.CountAsync(cancellationToken) >= MaxJobs)
            return (null, SyncJobChecks.Error("name", $"A space keeps at most {MaxJobs} sync jobs."));
        var now = DateTime.UtcNow;
        var job = new SyncJob { OwnerId = ownerId, Created = now };
        SyncJobChecks.Fill(job, input, now);
        db.SyncJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        return (job, null);
    }

    /// <summary>
    /// Changes a job; null when there is none. A job whose places change forgets what it wrote (its record names
    /// files of the old places).
    /// </summary>
    public async Task<(SyncJob? Job, Dictionary<string, string[]>? Errors)> UpdateAsync(
        int id,
        SyncJobInput input,
        CancellationToken cancellationToken
    )
    {
        if (SyncJobChecks.Check(input) is { } errors)
            return (null, errors);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.SyncJobs.FirstOrDefaultAsync(j => j.Id == id, cancellationToken) is not { } job)
            return (null, null);
        var placesBefore = SyncJobChecks.Places(job);
        SyncJobChecks.Fill(job, input, DateTime.UtcNow);
        if (SyncJobChecks.Places(job) != placesBefore)
        {
            await db.SyncRecords.Where(r => r.JobId == id).ExecuteDeleteAsync(cancellationToken);
            job.LastSourceFiles = null;
        }
        await db.SaveChangesAsync(cancellationToken);
        return (job, null);
    }

    /// <returns>false when there was no such job.</returns>
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.SyncRecords.Where(r => r.JobId == id).ExecuteDeleteAsync(cancellationToken);
        await db.TaskSchedules.Where(s => s.JobId == id).ExecuteDeleteAsync(cancellationToken);
        return await db.SyncJobs.Where(j => j.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    /// <summary>
    /// The end of a run: when, and how it went; the source's files when it walked all of it (null keeps the last).
    /// </summary>
    public async Task RecordRunAsync(int id, string summary, long? sourceFiles, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        await db
            .SyncJobs.Where(j => j.Id == id)
            .ExecuteUpdateAsync(
                set =>
                    set.SetProperty(j => j.LastRun, now)
                        .SetProperty(j => j.LastSummary, summary)
                        .SetProperty(j => j.LastSourceFiles, j => sourceFiles ?? j.LastSourceFiles),
                cancellationToken
            );
    }

    /// <summary>The errors of a job's words by field (the places' use is the caller's to check); null: fine.</summary>
    public static Dictionary<string, string[]>? Check(SyncJobInput input) => SyncJobChecks.Check(input);

    /// <summary>A place's folder as stored: the library's rules or a connection's; null when it is no path.</summary>
    public static string? Normalize(SyncPlace place) =>
        place.Connection is null ? LibraryPaths.NormalizeRelative(place.Path) : RemotePaths.Normalize(place.Path);
}
