using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Transfers.Jobs;

namespace Otools.Net.Sfe.Core.Sync.RunFiles;

/// <summary>
/// The record of what a sync job wrote (<see cref="SyncRecord"/>), read and written one folder at a time: a run never
/// holds more than the records of the folder it compares.
/// </summary>
public sealed class SyncRecords(IDbContextFactory<SfeDbContext> dbFactory)
{
    /// <summary>The records of the files of <paramref name="folder"/> (relative to the job), by name.</summary>
    public async Task<Dictionary<string, SyncRecord>> FolderAsync(
        int jobId,
        string folder,
        StringComparer names,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db
            .SyncRecords.AsNoTracking()
            .Where(r => r.JobId == jobId && r.Folder == folder)
            .ToListAsync(cancellationToken);
        var byName = new Dictionary<string, SyncRecord>(names);
        // The database may compare the folder more loosely than the source does: its exact spelling only.
        foreach (var row in rows.Where(r => string.Equals(r.Folder, folder, StringComparison.Ordinal)))
            byName[row.Name] = row;
        return byName;
    }

    /// <summary>Records a file the job wrote or took as is (again): the source read, the target there.</summary>
    public async Task SaveAsync(
        int jobId,
        string folder,
        (TransferEntry Source, TransferEntry Target) file,
        SyncRecord? known,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = known is null
            ? db.SyncRecords.Add(new SyncRecord { JobId = jobId, Folder = folder }).Entity
            : db.SyncRecords.Attach(known).Entity;
        Fill(row, file.Source, file.Target);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Forgets the records of files the source no longer has in <paramref name="folder"/>.</summary>
    public async Task ForgetAsync(IReadOnlyCollection<SyncRecord> gone, CancellationToken cancellationToken)
    {
        if (gone.Count == 0)
            return;
        var ids = gone.Select(r => r.Id).ToList();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var batch in ids.Chunk(500))
            await db.SyncRecords.Where(r => batch.Contains(r.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Forgets the records of a folder deleted at the target and of all it held.</summary>
    public async Task ForgetFolderAsync(int jobId, string folder, CancellationToken cancellationToken)
    {
        var below = folder + "/";
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .SyncRecords.Where(r => r.JobId == jobId && (r.Folder == folder || r.Folder.StartsWith(below)))
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>The number of files recorded for a job.</summary>
    public async Task<int> CountAsync(int jobId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.SyncRecords.CountAsync(r => r.JobId == jobId, cancellationToken);
    }

    private static void Fill(SyncRecord row, TransferEntry source, TransferEntry target)
    {
        row.Name = source.Name;
        row.SourceSize = source.Size ?? 0;
        row.SourceModified = source.Modified;
        row.SourceHash = Kept(source.Hash);
        row.TargetSize = target.Size ?? 0;
        row.TargetModified = target.Modified;
        row.TargetHash = Kept(target.Hash);
    }

    /// <summary>A hash too long for its column is not kept (the date compares instead).</summary>
    private static string? Kept(string? hash) => hash is { Length: <= RemoteIndexModel.MaxHashLength } ? hash : null;
}
