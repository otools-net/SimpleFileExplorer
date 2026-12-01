using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// The library's trash (agents/docs/features/trash.md): what is deleted goes to <c>trash/{guid}/{name}</c> in the work
/// folder (<see cref="WorkFolder"/>), with a <see cref="TrashEntry"/> keeping where it was, who deleted it, the tags of
/// its files and the folder rules and default tags of a folder, all given back by a restore. Purged after
/// <see cref="TrashOptions.RetentionDays"/> by a background task. The routes check rights and folder rules; the
/// callers hold the scan gate (<see cref="ScanCoordinator.TryBeginOperation"/>).
/// </summary>
public sealed partial class Trash(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    WorkFolder work,
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    TagService tags,
    FolderDefaultTags defaultTags,
    ThumbnailService thumbnails,
    TrickplayService trickplay,
    ScanCoordinator scans,
    TaskHistory history,
    TenantBinding tenant,
    IOptionsMonitor<SfeOptions> options,
    ILogger<Trash> logger,
    FolderRuleService? rules = null
) : IDisposable
{
    public const string FolderName = "trash";
    public const int MaxPageSize = 200;

    /// <summary>The count of the sidebar's Trash link stops here (shown "99+").</summary>
    public const int CountCap = 99;

    /// <summary>The purge runs by itself when the trash is used, at most this often.</summary>
    private static readonly TimeSpan AutomaticPurgeInterval = TimeSpan.FromHours(12);

    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private CancellationTokenSource? _current;
    private TrashPurgeState _state = TrashPurgeState.Idle;
    private int _purged;
    private DateTimeOffset? _started;
    private DateTimeOffset? _lastAutomatic;

    private readonly Lock _cacheGate = new();
    private Task _cacheDeletes = Task.CompletedTask;

    /// <summary>The purge running; for tests.</summary>
    internal Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>Caches of deleted files still being deleted in the background; for tests.</summary>
    internal Task CacheDeletes
    {
        get
        {
            lock (_cacheGate)
                return _cacheDeletes;
        }
    }

    /// <summary>
    /// Raised when an entry comes in or leaves (deleted, restored, purged), on that thread; for the change feed.
    /// </summary>
    public event Action? EntriesChanged;

    private long _entryChanges;

    /// <summary>
    /// How many times an entry came in or left since the start: a figure that moves when the trash's files took or
    /// freed space (the storage bar's cache, agents/docs/features/storage-usage.md).
    /// </summary>
    public long EntryChanges => Interlocked.Read(ref _entryChanges);

    public int RetentionDays => Math.Max(0, options.CurrentValue.Files.Trash.RetentionDays);

    /// <summary>
    /// The space deletes everything for good (<see cref="FileManagementOptions.DeletePermanently"/>).
    /// </summary>
    public bool AlwaysPermanent => options.CurrentValue.Files.DeletePermanently;

    /* ---------- The trash page ---------- */

    /// <summary>Newest first, the entries <paramref name="visible"/> lets through.</summary>
    /// <param name="before">The <see cref="TrashPage.Next"/> of the previous page.</param>
    public async Task<TrashPage> ListAsync(
        int? before,
        int? limit,
        Func<TrashItem, bool> visible,
        CancellationToken cancellationToken = default
    )
    {
        PurgeWhenDue();
        var size = Math.Clamp(limit ?? 50, 1, MaxPageSize);
        var items = new List<TrashItem>();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var cursor = before ?? int.MaxValue;
        var more = false;
        // What the person may see is decided per entry: read on until the page is full.
        while (items.Count <= size)
        {
            var batch = await db
                .TrashEntries.AsNoTracking()
                .Where(t => t.Id < cursor)
                .OrderByDescending(t => t.Id)
                .Take(size * 2)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
                break;
            cursor = batch[^1].Id;
            items.AddRange(batch.Select(ToItem).Where(visible));
            if (batch.Count < size * 2)
                break;
        }
        if (items.Count > size)
        {
            more = true;
            items.RemoveRange(size, items.Count - size);
        }
        return new TrashPage(items, more, more ? items[^1].Id : null, RetentionDays);
    }

    /// <summary>
    /// How many entries <paramref name="visible"/> lets through, up to <see cref="CountCap"/>: read newest first in
    /// batches, as the pages, and never further than one past the cap.
    /// </summary>
    public async Task<TrashCount> CountAsync(
        Func<TrashItem, bool> visible,
        CancellationToken cancellationToken = default
    )
    {
        const int BatchSize = MaxPageSize;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var cursor = int.MaxValue;
        var count = 0;
        while (count <= CountCap)
        {
            var batch = await db
                .TrashEntries.AsNoTracking()
                .Where(t => t.Id < cursor)
                .OrderByDescending(t => t.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
                break;
            cursor = batch[^1].Id;
            count += batch.Select(ToItem).Count(visible);
            if (batch.Count < BatchSize)
                break;
        }
        return new TrashCount(Math.Min(count, CountCap), count > CountCap);
    }

    /// <summary>What every entry holds, added up by the database: two queries, whatever the trash's length.</summary>
    public async Task<TrashSize> SizeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bytes = await db.TrashEntries.SumAsync(t => t.Size ?? 0, cancellationToken);
        var unknown = await db.TrashEntries.CountAsync(t => t.Size == null, cancellationToken);
        return new TrashSize(bytes, unknown);
    }

    public async Task<TrashItem?> FindAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TrashEntries.AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => ToItem(t))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /* ---------- Parts ---------- */

    internal string StoragePath(TrashEntry entry) =>
        Path.Combine(
            entry.Location == WorkFolderLocation.Server ? work.ServerPath : work.LibraryPath,
            FolderName,
            entry.Folder,
            entry.Name
        );

    private void TryDeleteHolder(TrashEntry entry)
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

    private void TellEntriesChanged()
    {
        Interlocked.Increment(ref _entryChanges);
        try
        {
            EntriesChanged?.Invoke();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "A listener of the trash's changes failed");
        }
    }

    private void Changed(string full)
    {
        if (Path.GetDirectoryName(full) is { } parent)
            browser.Invalidate(parent);
        tags.InvalidateFileCounts();
    }

    /// <summary>The thumbnails and trickplay of deleted files go, in the background (a folder can hold many).</summary>
    private void DeleteCachesLater(IReadOnlyList<string> files)
    {
        if (files.Count == 0)
            return;
        lock (_cacheGate)
        {
            _cacheDeletes = _cacheDeletes.ContinueWith(
                _ =>
                {
                    foreach (var file in files)
                    {
                        try
                        {
                            File.Delete(thumbnails.GetCachePath(file));
                            var folder = trickplay.GetCacheFolder(file);
                            if (Directory.Exists(folder))
                                Directory.Delete(folder, recursive: true);
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            logger.LogDebug(ex, "Could not delete the cached previews of {File}", file);
                        }
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default
            );
        }
    }

    internal static TrashItem ToItem(TrashEntry entry) =>
        new(
            entry.Id,
            entry.Path,
            entry.Name,
            entry.IsFolder,
            entry.Size,
            entry.Files,
            new DateTimeOffset(DateTime.SpecifyKind(entry.DeletedAt, DateTimeKind.Utc)),
            entry.DeletedBy,
            entry.DeletedById,
            entry.Rules is not null,
            entry.Kind == TrashEntryKind.PreviousVersion
        );

    private static string ParentOf(string path) =>
        path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : string.Empty;

    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
        _current?.Dispose();
    }
}
