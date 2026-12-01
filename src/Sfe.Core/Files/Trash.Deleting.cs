using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>Deleting to the trash or for good: the entry, the disk, what the index and folder settings kept.</summary>
public sealed partial class Trash
{
    /// <summary>
    /// Moves <paramref name="full"/> to the trash: its entry first (a crash then leaves an entry to purge, never a file
    /// lost), the disk, then the tags of its files and a folder's rules into the entry and its index rows out.
    /// </summary>
    /// <exception cref="IOException">The disk refused (in use, a folder with links on another drive...).</exception>
    /// <exception cref="UnauthorizedAccessException">The server's account may not change it.</exception>
    internal async Task<int> MoveInAsync(
        string full,
        string relative,
        bool isFolder,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var entry = await AddEntryAsync(full, relative, isFolder, actor, cancellationToken);
        var holder = Path.Combine(work.Get(FolderName), entry.Folder);
        try
        {
            MoveToHolder(full, holder, entry);
        }
        catch
        {
            await ForgetAsync(entry.Id, holder);
            throw;
        }

        // The disk has changed: what follows can't undo it.
        await TryKeepTagsAndForgetRowsAsync(entry.Id, full, relative);
        if (isFolder)
            await KeepFolderSettingsAsync(entry.Id, relative);

        Changed(full);
        TellEntriesChanged();
        logger.LogInformation("{Account} deleted {Path} to the trash", actor.Name, relative);
        PurgeWhenDue();
        return entry.Id;
    }

    /// <summary>
    /// Keeps a copy of the file <paramref name="full"/> in the trash as its previous version, before an editor saves
    /// over it (agents/docs/features/text-editor.md): the file stays where it is, with its tags, index row and
    /// previews. Restored, the copy comes back next to it (" (2)").
    /// </summary>
    /// <exception cref="IOException">The disk refused.</exception>
    /// <exception cref="UnauthorizedAccessException">The server's account may not read it or write to the
    /// trash.</exception>
    internal async Task<int> CopyInAsync(
        string full,
        string relative,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var entry = new TrashEntry
        {
            Path = relative,
            Name = Path.GetFileName(full),
            IsFolder = false,
            Size = new FileInfo(full).Length,
            DeletedAt = DateTime.UtcNow,
            DeletedById = actor.AccountId,
            DeletedBy = actor.Name,
            Location = work.Location,
            Folder = Guid.NewGuid().ToString("N"),
            Kind = TrashEntryKind.PreviousVersion,
        };
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            db.TrashEntries.Add(entry);
            await db.SaveChangesAsync(cancellationToken);
        }
        var holder = Path.Combine(work.Get(FolderName), entry.Folder);
        try
        {
            Directory.CreateDirectory(holder);
            File.Copy(full, Path.Combine(holder, entry.Name));
        }
        catch
        {
            await ForgetAsync(entry.Id, holder);
            throw;
        }
        TellEntriesChanged();
        logger.LogInformation("{Account} kept the previous version of {Path} in the trash", actor.Name, relative);
        PurgeWhenDue();
        return entry.Id;
    }

    /// <summary>
    /// Deletes <paramref name="full"/> for good: the disk, then its index rows, folder rules, default tags and cached
    /// previews.
    /// </summary>
    internal async Task DeleteForGoodAsync(
        string full,
        string relative,
        bool isFolder,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        // The files whose previews go with them, read before their rows go.
        List<string> cached;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            cached = isFolder
                ? await db
                    .Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, full))
                    .Select(f => f.FullName)
                    .ToListAsync(cancellationToken)
                : [full];
        }

        FileTree.Delete(full);

        try
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            await ForgetRowsAsync(db, full, CancellationToken.None);
            if (isFolder && rules is not null && tenant.TenantId is { } tenantId)
                await rules.TakeTreeAsync(tenantId, relative, CancellationToken.None);
            if (isFolder)
                await defaultTags.TakeTreeAsync(relative, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "What SFE kept about {Path} could not all be forgotten: the next scan does",
                relative
            );
        }
        DeleteCachesLater(cached);
        Changed(full);
        logger.LogInformation("{Account} deleted {Path} permanently", actor.Name, relative);
    }

    private async Task<(long? Size, int? Files)> MeasureAsync(
        string full,
        bool isFolder,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var indexed = db.Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, full));
        var files = await indexed.CountAsync(cancellationToken);
        if (!isFolder)
            return (new FileInfo(full).Length, null);
        if (files == 0 && !await db.Directories.AnyAsync(d => d.FullName == full, cancellationToken))
            return (null, null);
        return (await indexed.SumAsync(f => (long?)f.Size, cancellationToken) ?? 0, files);
    }

    /// <summary>
    /// The tags of the files at or below <paramref name="full"/> go into the entry; their index rows go away (not as
    /// missing files).
    /// </summary>
    private async Task KeepTagsAndForgetRowsAsync(int entryId, string full, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            // From the links (a join): SQLite can't run the APPLY a SelectMany over the files makes.
            var tagged = await db
                .FileTags.AsNoTracking()
                .Where(SearchPredicateBuilder.InTree<FileTag>(db, l => l.File!.FullName, full))
                .Select(l => new { l.File!.FullName, l.TagId })
                .ToListAsync(cancellationToken);
            foreach (var link in tagged)
            {
                db.TrashTags.Add(
                    new TrashTag
                    {
                        TrashEntryId = entryId,
                        Path =
                            link.FullName.Length <= full.Length
                                ? string.Empty
                                : link.FullName[(full.Length + 1)..].Replace(Path.DirectorySeparatorChar, '/'),
                        TagId = link.TagId,
                    }
                );
            }
            await db.SaveChangesAsync(cancellationToken);
            await ForgetRowsAsync(db, full, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            db.ChangeTracker.Clear();
        });
    }

    private static async Task ForgetRowsAsync(SfeDbContext db, string full, CancellationToken cancellationToken)
    {
        // A folder's files go with it (cascade); a file alone by its own row.
        await db
            .Directories.Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, full))
            .ExecuteDeleteAsync(cancellationToken);
        await db.Files.Where(f => f.FullName == full).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>An entry whose disk step failed: nothing of it stays.</summary>
    private async Task ForgetAsync(int entryId, string holder)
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

    /// <summary>The entry of what is moved to the trash, measured and saved before the disk changes.</summary>
    private async Task<TrashEntry> AddEntryAsync(
        string full,
        string relative,
        bool isFolder,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var (size, files) = await MeasureAsync(full, isFolder, cancellationToken);
        var entry = new TrashEntry
        {
            Path = relative,
            Name = Path.GetFileName(full),
            IsFolder = isFolder,
            Size = size,
            Files = files,
            DeletedAt = DateTime.UtcNow,
            DeletedById = actor.AccountId,
            DeletedBy = actor.Name,
            Location = work.Location,
            Folder = Guid.NewGuid().ToString("N"),
        };
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.TrashEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        return entry;
    }

    private static void MoveToHolder(string full, string holder, TrashEntry entry)
    {
        Directory.CreateDirectory(holder);
        FileTree.Move(full, Path.Combine(holder, entry.Name), entry.IsFolder);
    }

    /// <summary>The tags into the entry, the index rows out; best effort (the next scan forgets the rows).</summary>
    private async Task TryKeepTagsAndForgetRowsAsync(int entryId, string full, string relative)
    {
        try
        {
            await KeepTagsAndForgetRowsAsync(entryId, full, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "The index rows of {Path} could not be moved to the trash: the next scan forgets them",
                relative
            );
        }
    }

    /// <summary>A folder's rules and default tags, of it and below, taken into its entry; each best effort.</summary>
    private async Task KeepFolderSettingsAsync(int entryId, string relative)
    {
        if (rules is not null && tenant.TenantId is { } tenantId)
        {
            await TryKeepWithEntryAsync(
                entryId,
                () => rules.TakeTreeAsync(tenantId, relative, CancellationToken.None),
                t => t.Rules,
                ex =>
                    logger.LogWarning(ex, "The folder rules of {Path} could not be kept with it in the trash", relative)
            );
        }

        await TryKeepWithEntryAsync(
            entryId,
            () => defaultTags.TakeTreeAsync(relative, CancellationToken.None),
            t => t.DefaultTags,
            ex => logger.LogWarning(ex, "The default tags of {Path} could not be kept with it in the trash", relative)
        );
    }

    /// <summary>
    /// What <paramref name="take"/> takes off the folder kept as JSON in the entry's <paramref name="column"/>;
    /// a failure is only logged.
    /// </summary>
    private async Task TryKeepWithEntryAsync<T>(
        int entryId,
        Func<Task<IReadOnlyList<T>>> take,
        Expression<Func<TrashEntry, string?>> column,
        Action<Exception> logFailure
    )
    {
        try
        {
            await KeepWithEntryAsync(entryId, take, column);
        }
        catch (Exception ex)
        {
            logFailure(ex);
        }
    }

    private async Task KeepWithEntryAsync<T>(
        int entryId,
        Func<Task<IReadOnlyList<T>>> take,
        Expression<Func<TrashEntry, string?>> column
    )
    {
        var kept = await take();
        if (kept.Count == 0)
            return;
        await using var db = await dbFactory.CreateDbContextAsync();
        await db
            .TrashEntries.Where(t => t.Id == entryId)
            .ExecuteUpdateAsync(s => s.SetProperty(column, JsonSerializer.Serialize(kept)));
    }
}
