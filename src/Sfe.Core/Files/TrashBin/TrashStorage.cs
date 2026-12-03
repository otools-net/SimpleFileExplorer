using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// The trash's entries and where their files are kept: one row per entry, one folder per entry
/// (<c>trash/{guid}/{name}</c> in the work folder where it was deleted, <see cref="WorkFolder"/>).
/// </summary>
public sealed class TrashStorage(IDbContextFactory<SfeDbContext> dbFactory, WorkFolder work, ILogger<Trash> logger)
{
    /// <summary>The work folder new entries go to.</summary>
    internal WorkFolderLocation Location => work.Location;

    /// <summary>Where the file or folder of <paramref name="entry"/> is kept.</summary>
    internal string StoragePath(TrashEntry entry) =>
        Path.Combine(
            entry.Location == WorkFolderLocation.Server ? work.ServerPath : work.LibraryPath,
            Trash.FolderName,
            entry.Folder,
            entry.Name
        );

    /// <summary>The folder a new entry's file goes in (its parent made when needed).</summary>
    internal string NewHolder(TrashEntry entry) => Path.Combine(work.Get(Trash.FolderName), entry.Folder);

    internal async Task AddAsync(TrashEntry entry, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.TrashEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }

    internal async Task<TrashEntry?> FindAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.TrashEntries.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    /// <summary>The entry with the tags its files had.</summary>
    internal async Task<TrashEntry?> FindWithTagsAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TrashEntries.Include(t => t.Tags)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    /// <summary>The entry's row deleted (its tags with it).</summary>
    internal async Task DeleteRowAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.TrashEntries.Where(t => t.Id == id).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>The ids of the entries deleted more than <paramref name="days"/> ago, oldest first.</summary>
    internal async Task<List<int>> ExpiredAsync(int days, CancellationToken cancellationToken)
    {
        var limit = DateTime.UtcNow.AddDays(-days);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TrashEntries.Where(t => t.DeletedAt < limit)
            .OrderBy(t => t.Id)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>An entry whose disk step failed: nothing of it stays.</summary>
    internal async Task TryForgetAsync(int entryId, string holder)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            await db.TrashEntries.Where(t => t.Id == entryId).ExecuteDeleteAsync();
            if (Directory.Exists(holder) && !Directory.EnumerateFileSystemEntries(holder).Any())
                Directory.Delete(holder);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not forget trash entry {Id}", entryId);
        }
    }

    /// <summary>The entry's own folder deleted when nothing is left in it.</summary>
    internal void TryDeleteHolder(TrashEntry entry)
    {
        try
        {
            var holder = Path.GetDirectoryName(StoragePath(entry))!;
            if (Directory.Exists(holder) && !Directory.EnumerateFileSystemEntries(holder).Any())
                Directory.Delete(holder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(ex, "Could not delete the trash folder of entry {Id}", entry.Id);
        }
    }
}
