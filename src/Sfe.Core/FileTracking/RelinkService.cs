using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Notes;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;
using static Otools.Net.Sfe.Core.FileTracking.RelinkCandidates;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// Gives the tags, rating and favourites of missing files (files with any of them that a scan no longer found, see
/// <see cref="MissingFileRecorder"/>) back to them where they turned up: moved, renamed, or at the same place once
/// their drive is back.
/// </summary>
/// <remarks>
/// Scans visit folders in no useful order, so a moved file can be indexed at its new place before or after its old
/// place is found empty, in the same scan or another one. Matching therefore runs after each scan
/// (<see cref="ScanCoordinator"/>) over every missing file, rather than when a file disappears.
/// </remarks>
public sealed class RelinkService(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    DirectoryIndexer indexer,
    TagService tags,
    DuplicateFinder finder,
    RelinkPreviews previews,
    IOptionsMonitor<SfeOptions> options,
    ILogger<RelinkService> logger
)
{
    /// <summary>Most missing files in a page.</summary>
    public const int MaxPageSize = 500;

    /// <summary>Missing files in a page when no limit is asked for.</summary>
    public const int DefaultPageSize = 100;

    /// <summary>Candidates listed per missing file.</summary>
    public const int MaxCandidates = 10;

    /// <summary>Missing files matched per round trip in a pass.</summary>
    private const int BatchSize = 500;

    private readonly SemaphoreSlim _gate = new(1, 1);

    private RelinkOptions Settings => options.CurrentValue.FileTracking.Relink;

    /// <summary>
    /// Relinks every missing file that has exactly one likely new place, and forgets those kept longer than
    /// <see cref="RelinkOptions.RetentionDays"/>. Does nothing while relinking is off.
    /// </summary>
    public async Task<RelinkPassResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var settings = Settings;
        if (!settings.Enabled)
            return new RelinkPassResult(0, 0, 0);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await RunPassAsync(settings, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<RelinkPassResult> RunPassAsync(RelinkOptions settings, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var forgotten = 0;
        if (settings.RetentionDays > 0)
        {
            var limit = DateTime.Now.AddDays(-settings.RetentionDays);
            forgotten = await db.MissingFiles.Where(m => m.MissingSince < limit).ExecuteDeleteAsync(cancellationToken);
        }

        var relinked = await RelinkAllAsync(db, settings.MatchByName, cancellationToken);
        var remaining = await db.MissingFiles.CountAsync(cancellationToken);
        if (relinked + forgotten > 0)
        {
            logger.LogInformation(
                "Relinked {Relinked} moved files, forgot {Forgotten} missing for too long; "
                    + "{Remaining} still missing",
                relinked,
                forgotten,
                remaining
            );
        }

        return new RelinkPassResult(relinked, forgotten, remaining);
    }

    /// <summary>
    /// Relinks the missing files that have one likely new place, by batches in order of their id; a file taken by
    /// one is not given to another.
    /// </summary>
    /// <returns>Missing files relinked.</returns>
    private async Task<int> RelinkAllAsync(SfeDbContext db, bool matchByName, CancellationToken cancellationToken)
    {
        var relinked = 0;
        var used = new HashSet<int>();
        var lastId = 0;
        while (true)
        {
            var batch = await db
                .MissingFiles.AsNoTracking()
                .Where(m => m.Id > lastId)
                .OrderBy(m => m.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
                return relinked;
            lastId = batch[^1].Id;

            var candidates = await RelinkCandidates.FindAsync(db, paths, batch, matchByName, cancellationToken);
            foreach (var missing in batch)
            {
                if (Choose(missing, candidates[missing.Id], used) is not { } target)
                    continue;
                used.Add(target.Id);
                await RelinkAsync(db, missing, target, cancellationToken);
                relinked++;
            }
        }
    }

    /// <summary>
    /// The new place of a missing file: among the files indexed after it (a moved file is indexed again; an older
    /// identical file is another copy), the only one, or else the only one with its name.
    /// </summary>
    private static Candidate? Choose(MissingFile missing, IEnumerable<Candidate> candidates, HashSet<int> used)
    {
        var later = candidates.Where(c => c.RegisterTime > missing.RegisterTime && !used.Contains(c.Id)).ToList();
        if (later.Count > 1)
            later = later.Where(c => c.SameName).ToList();
        return later.Count == 1 ? later[0] : null;
    }

    /// <summary>Missing files to relink, oldest first, with the indexed files that may be them.</summary>
    /// <param name="after"><see cref="MissingFileResults.Next"/> of the previous page.</param>
    /// <param name="limit">Missing files per page; null for <see cref="DefaultPageSize"/>, at most <see
    /// cref="MaxPageSize"/>.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <param name="visible">
    /// Where the asker may see files (folder rules): only the missing files that were there, and the candidates that
    /// are there, are listed (a missing file outside the library's folder is never listed then); null = everywhere.
    /// </param>
    public async Task<MissingFileResults> ListAsync(
        int? after,
        int? limit,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        var pageSize = Math.Clamp(limit ?? DefaultPageSize, 1, MaxPageSize);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.MissingFiles.AsNoTracking().WhereVisible(db, visible, m => m.FullName, paths);
        var total = after is null ? await query.CountAsync(cancellationToken) : (int?)null;
        if (after is { } afterId)
            query = query.Where(m => m.Id > afterId);
        var page = await query.OrderBy(m => m.Id).Take(pageSize + 1).ToListAsync(cancellationToken);
        var files = page.Take(pageSize).ToList();

        var ids = files.Select(m => m.Id).ToList();
        var links = (
            await db
                .MissingFileTags.Where(l => ids.Contains(l.MissingFileId))
                .Select(l => new { l.MissingFileId, l.TagId })
                .ToListAsync(cancellationToken)
        ).ToLookup(l => l.MissingFileId, l => l.TagId);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var candidates = await RelinkCandidates.FindAsync(db, paths, files, Settings.MatchByName, cancellationToken);

        var items = files
            .Select(m => new MissingFileInfo(
                m.Id,
                paths.ToRelative(m.FullName) ?? m.FullName,
                Path.GetFileName(m.FullName),
                m.Size,
                new DateTimeOffset(DateTime.SpecifyKind(m.LastWriteTime, DateTimeKind.Local)),
                new DateTimeOffset(DateTime.SpecifyKind(m.MissingSince, DateTimeKind.Local)),
                TagService.Summaries(graph, links[m.Id]),
                ShownCandidates(candidates[m.Id], visible, graph)
            ))
            .ToList();

        var hasMore = page.Count > pageSize;
        return new MissingFileResults(items, total, hasMore, hasMore ? files[^1].Id : null, Settings.Enabled);
    }

    /// <summary>The candidates of a missing file the asker may see, same name first, as items of the library.</summary>
    private List<LibraryItem> ShownCandidates(
        IEnumerable<RelinkCandidates.Candidate> found,
        PathFilter? visible,
        TagGraph graph
    ) =>
        found
            .Where(c => visible is null || (paths.ToRelative(c.FullName) is { } relative && visible.Includes(relative)))
            .OrderByDescending(c => c.SameName)
            .ThenBy(c => c.FullName, StringComparer.CurrentCultureIgnoreCase)
            .Take(MaxCandidates)
            .Select(c =>
                finder.ToItem(c.FullName, c.Extension, c.Size, c.LastWriteTime, TagService.Summaries(graph, c.TagIds))
            )
            .OfType<LibraryItem>()
            .ToList();

    /// <summary>
    /// Gives the tags of a missing file to a file of the library chosen by the user, and forgets the missing file.
    /// </summary>
    /// <param name="missingId">The missing file's id.</param>
    /// <param name="relativePath">Any existing file: it is indexed if needed.</param>
    /// <param name="cancellationToken">Stops the relinking.</param>
    /// <param name="visible">Where the asker may see files: a missing file that was elsewhere is not found.</param>
    public async Task<RelinkStatus> RelinkAsync(
        int missingId,
        string? relativePath,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        if (!paths.TryResolve(relativePath, out var fullPath) || !File.Exists(fullPath))
            return RelinkStatus.InvalidPath;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (
            !await db
                .MissingFiles.WhereVisible(db, visible, m => m.FullName, paths)
                .AnyAsync(m => m.Id == missingId, cancellationToken)
        )
        {
            return RelinkStatus.NotFound;
        }

        var ids = await indexer.IndexFilesAsync([fullPath], cancellationToken);
        if (!ids.TryGetValue(fullPath, out var fileId))
            return RelinkStatus.InvalidPath;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var target = await db
                .Files.Where(f => f.Id == fileId)
                .Select(f => new Candidate(
                    f.Id,
                    f.FullName,
                    f.Extension,
                    f.Size,
                    f.LastWriteTime,
                    f.RegisterTime,
                    f.Sha1,
                    true,
                    new List<int>()
                ))
                .FirstAsync(cancellationToken);
            // A pass may have relinked it in the meantime.
            if (
                await db.MissingFiles.AsNoTracking().FirstOrDefaultAsync(m => m.Id == missingId, cancellationToken)
                is not { } missing
            )
            {
                return RelinkStatus.NotFound;
            }

            await RelinkAsync(db, missing, target, cancellationToken);
            return RelinkStatus.Relinked;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Forgets a missing file and its tags (all of them when <paramref name="missingId"/> is null).</summary>
    /// <param name="missingId">The missing file's id; null for all of them.</param>
    /// <param name="cancellationToken">Stops the change.</param>
    /// <param name="visible">Where the asker may see files: only the missing files that were there are
    /// forgotten.</param>
    /// <returns>Missing files forgotten.</returns>
    public async Task<int> ForgetAsync(
        int? missingId,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = missingId is { } id ? db.MissingFiles.Where(m => m.Id == id) : db.MissingFiles;
        var query = rows.WhereVisible(db, visible, m => m.FullName, paths);
        return await query.ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Missing files in the whole library.</summary>
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.MissingFiles.CountAsync(cancellationToken);
    }

    /// <summary>
    /// Moves the tags, favourites and collections of the missing file to <paramref name="target"/>, with its rating and
    /// description (unless the target has them) and its cached previews, and forgets it.
    /// </summary>
    private async Task RelinkAsync(
        SfeDbContext db,
        MissingFile missing,
        Candidate target,
        CancellationToken cancellationToken
    )
    {
        var missingId = missing.Id;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var tagIds = await db
                    .MissingFileTags.Where(l => l.MissingFileId == missingId)
                    .Select(l => l.TagId)
                    .ToListAsync(cancellationToken);
                var existing = await db
                    .FileTags.Where(l => l.FileId == target.Id)
                    .Select(l => l.TagId)
                    .ToListAsync(cancellationToken);
                foreach (var tagId in tagIds.Except(existing))
                    db.FileTags.Add(new FileTag { FileId = target.Id, TagId = tagId });
                await db.SaveChangesAsync(cancellationToken);
                var userIds = await db
                    .MissingFileFavourites.Where(f => f.MissingFileId == missingId)
                    .Select(f => f.UserId)
                    .ToListAsync(cancellationToken);
                await FavouriteRows.GiveAsync(db, target.Id, userIds, cancellationToken);
                var places = await db
                    .MissingFileCollectionItems.Where(i => i.MissingFileId == missingId)
                    .Select(i => new { i.CollectionId, i.Position })
                    .ToListAsync(cancellationToken);
                await CollectionRows.GiveAsync(
                    db,
                    target.Id,
                    [.. places.Select(p => (p.CollectionId, p.Position))],
                    cancellationToken
                );
                await FileNoteRows.GiveFromMissingAsync(db, missingId, target.Id, cancellationToken);
                if (missing.Rating is { } rating)
                {
                    await db
                        .Files.Where(f => f.Id == target.Id && f.Rating == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(f => f.Rating, rating), cancellationToken);
                }
                await db.MissingFiles.Where(m => m.Id == missingId).ExecuteDeleteAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        });

        tags.InvalidateFileCounts();
        previews.Move(missing.FullName, target.FullName);
        logger.LogInformation("Relinked {Old} to {New}", missing.FullName, target.FullName);
    }
}
