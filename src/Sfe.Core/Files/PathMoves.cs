using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// The one place where what SFE keeps by path follows a file or folder renamed or moved on the disk
/// (agents/docs/features/path-moves.md): the index rows (so tags stay on their files), the library's settings naming
/// folders, task schedules, default tags (and those of the new place given to the files), quick links, home folders,
/// recent files, the thumbnail and trickplay caches (with the video fingerprints), the listings kept, the tag counts.
/// Folder rules are moved around the disk step by <see cref="FolderRuleService.BeginMoveAsync"/>.
/// </summary>
/// <remarks>
/// Called once the disk has changed: nothing here can undo it, so each part is done on its own, and one that fails is
/// logged and left for the next scan (index rows of the old place become missing files, then relink) or for lazy
/// rebuilding (caches).
/// </remarks>
public sealed partial class PathMoves(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    TagService tags,
    FolderDefaultTags defaultTags,
    ThumbnailService thumbnails,
    TrickplayService trickplay,
    SettingsService settings,
    TenantBinding tenant,
    ILogger<PathMoves> logger,
    QuickLinkService? quickLinks = null,
    HomeFolderService? homeFolders = null,
    RecentFileService? recentFiles = null
)
{
    /// <summary>Longer than any path: what <c>SUBSTRING</c> keeps of the end of a path (the rest of it).</summary>
    private const int PathRest = 32767;

    /// <summary>
    /// What SFE keeps of <paramref name="from"/> (and below it, for a folder) follows it to <paramref name="to"/>
    /// (full paths inside the library). The disk has changed already.
    /// </summary>
    public async Task MoveAsync(string from, string to, bool isFolder, CancellationToken cancellationToken = default)
    {
        var move = PathMove.Of(paths, from, to, isFolder);
        await StepAsync(move, "index rows", () => MoveIndexAsync(move.From, move.To, isFolder, cancellationToken));
        if (isFolder)
            await MoveFolderPathsAsync(move, cancellationToken);
        // Moved into another folder: its files get the default tags of their new place.
        await StepAsync(move, "default tags of the new place", () =>
            defaultTags.ApplyAfterMoveAsync(move.From, move.To, isFolder, cancellationToken)
        );
        await StepAsync(move, "previous versions", () =>
            MoveVersionsAsync(move.FromRelative, move.ToRelative, cancellationToken)
        );
        await MoveAccountPathsAsync(move, cancellationToken);

        tags.InvalidateFileCounts();
        foreach (
            var folder in new[] { Path.GetDirectoryName(move.From), Path.GetDirectoryName(move.To), move.From, move.To }
        )
        {
            if (folder is not null)
                browser.Invalidate(folder);
        }

        if (isFolder)
            QueueCacheMoves(move.From, move.To);
        else
            MoveCache(move.From, move.To);
    }

    /// <summary>The library's settings, task schedules and default tags naming a moved folder or below.</summary>
    private async Task MoveFolderPathsAsync(PathMove move, CancellationToken cancellationToken)
    {
        await StepAsync(move, "settings", () => MoveSettingsAsync(move, cancellationToken));
        await StepAsync(move, "task schedules", () =>
            MoveSchedulesAsync(move.FromRelative, move.ToRelative, cancellationToken)
        );
        await StepAsync(move, "default tags", () =>
            defaultTags.MoveAsync(move.FromRelative, move.ToRelative, cancellationToken)
        );
    }

    private async Task MoveSettingsAsync(PathMove move, CancellationToken cancellationToken)
    {
        var keys = await settings.MoveFolderPathsAsync(
            move.FromRelative,
            move.ToRelative,
            cancellationToken: cancellationToken
        );
        if (keys.Count > 0)
        {
            logger.LogInformation(
                "Settings {Keys} follow {From} to {To}",
                string.Join(", ", keys),
                move.FromRelative,
                move.ToRelative
            );
        }
    }

    /// <summary>What accounts keep by path here: quick links, home folders (of a folder), recent files.</summary>
    private async Task MoveAccountPathsAsync(PathMove move, CancellationToken cancellationToken)
    {
        var (fromRelative, toRelative) = (move.FromRelative, move.ToRelative);
        if (quickLinks is not null && tenant.TenantId is { } tenantId)
        {
            await StepAsync(move, "quick links", () =>
                quickLinks.MovePathsAsync(tenantId, fromRelative, toRelative, cancellationToken)
            );
        }
        if (move.IsFolder && homeFolders is not null && tenant.TenantId is { } library)
        {
            await StepAsync(move, "home folders", () =>
                homeFolders.MovePathsAsync(library, fromRelative, toRelative, cancellationToken)
            );
        }
        if (recentFiles is not null && tenant.TenantId is { } space)
        {
            await StepAsync(move, "recent files", () =>
                recentFiles.MovePathsAsync(space, fromRelative, toRelative, cancellationToken)
            );
        }
    }

    /// <summary>One part of a move, done on its own: a failure is logged and the next part goes on.</summary>
    private async Task StepAsync(PathMove move, string what, Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "The {What} of {From} could not follow it to {To}",
                what,
                move.FromRelative,
                move.ToRelative
            );
        }
    }

    /// <summary>
    /// The index rows of <paramref name="from"/> (and below it) take the new path, in one transaction, keeping their
    /// ids: tags, fingerprints and resolutions stay. Rows left at <paramref name="to"/> by something no longer there
    /// are forgotten first (tagged files kept as missing).
    /// </summary>
    private async Task MoveIndexAsync(string from, string to, bool isFolder, CancellationToken cancellationToken)
    {
        // A case-only rename on Windows: the same place for the file system (and the index's collation).
        if (!LibraryPaths.PathComparer.Equals(from, to))
            await indexer.ForgetAsync(to, cancellationToken);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            if (isFolder)
                await MoveFolderRowsAsync(db, from, to, cancellationToken);
            else
                await MoveFileRowAsync(db, from, to, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    /// <summary>The folder's row and the rows below it take the new path; the folder its name and parent.</summary>
    private async Task MoveFolderRowsAsync(SfeDbContext db, string from, string to, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(to);
        var parent = Path.GetDirectoryName(to);
        var cut = from.Length;
        var parentId = parent is null
            ? null
            : await indexer.FolderIdAsync(db, parent, create: false, cancellationToken);
        await db
            .Directories.Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, from))
            .ExecuteUpdateAsync(
                s => s.SetProperty(d => d.FullName, d => to + d.FullName.Substring(cut, PathRest)),
                cancellationToken
            );
        await db
            .Directories.Where(d => d.FullName == to)
            .ExecuteUpdateAsync(
                s => s.SetProperty(d => d.Name, name).SetProperty(d => d.ParentId, parentId),
                cancellationToken
            );
        await db
            .Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, from))
            .ExecuteUpdateAsync(
                s => s.SetProperty(f => f.FullName, f => to + f.FullName.Substring(cut, PathRest)),
                cancellationToken
            );
    }

    /// <summary>
    /// The file's row takes the new path, name and folder; a file's row needs its folder's: made when the folder has
    /// none yet (a file moved into a folder never scanned).
    /// </summary>
    private async Task MoveFileRowAsync(SfeDbContext db, string from, string to, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(to);
        var parent = Path.GetDirectoryName(to);
        var file = db.Files.Where(f => f.FullName == from);
        if (
            parent is null
            || !await file.AnyAsync(cancellationToken)
            || await indexer.FolderIdAsync(db, parent, create: true, cancellationToken) is not { } folderId
        )
        {
            // Its folder can't be indexed: the file isn't either, as after a scan.
            await file.ExecuteDeleteAsync(cancellationToken);
            return;
        }

        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        await file.ExecuteUpdateAsync(
            s =>
                s.SetProperty(f => f.FullName, to)
                    .SetProperty(f => f.Name, stem)
                    .SetProperty(f => f.Extension, extension)
                    .SetProperty(f => f.DirectoryId, folderId),
            cancellationToken
        );
    }

    /// <summary>Schedules scanning the folder (or one below it) scan it at its new place.</summary>
    private async Task MoveSchedulesAsync(string from, string to, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // A few schedules per library: read them all and compare as the file system does.
        var schedules = await db
            .TaskSchedules.Where(s => s.Path != null && s.Path != "")
            .ToListAsync(cancellationToken);
        foreach (var schedule in schedules)
        {
            if (
                LibraryPaths.NormalizeRelative(schedule.Path) is { Length: > 0 } path
                && FolderPolicy.IsSameOrBelow(path, from)
            )
            {
                schedule.Path = to + path[from.Length..];
            }
        }
        if (await db.SaveChangesAsync(cancellationToken) is var changed and > 0)
            logger.LogInformation("{Count} task schedules follow {From} to {To}", changed, from, to);
    }

    /// <summary>
    /// The previous versions kept in the trash (<see cref="PreviousVersions"/>) follow their file: they are few (the
    /// trash is purged), so all are read and compared as the file system does. Deleted entries keep where they were.
    /// </summary>
    private async Task MoveVersionsAsync(string from, string to, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var versions = await db
            .TrashEntries.Where(t => t.Kind == TrashEntryKind.PreviousVersion)
            .ToListAsync(cancellationToken);
        foreach (var version in versions.Where(v => FolderPolicy.IsSameOrBelow(v.Path, from)))
            version.Path = to + version.Path[from.Length..];
        if (await db.SaveChangesAsync(cancellationToken) is var changed and > 0)
            logger.LogInformation("{Count} previous versions follow {From} to {To}", changed, from, to);
    }

    /// <summary>
    /// The folder <paramref name="full"/>, emptied by a merge into another and taken off the disk: its index row and
    /// default tags go (what it held went with what SFE knew of each). Settings, schedules and quick links naming it
    /// stay, as for a deleted folder.
    /// </summary>
    public async Task ForgetMergedAsync(string full, CancellationToken cancellationToken = default)
    {
        full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(full));
        try
        {
            await indexer.ForgetAsync(full, cancellationToken);
            if (paths.ToRelative(full) is { Length: > 0 } relative)
                await defaultTags.TakeTreeAsync(relative, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "The index row of {Folder}, merged into another, stays: the next scan forgets it",
                full
            );
        }
        browser.Invalidate(Path.GetDirectoryName(full)!);
    }

    /// <summary>A file or folder moved: its old and new full paths, the same in the library, if a folder.</summary>
    private sealed record PathMove(string From, string To, string FromRelative, string ToRelative, bool IsFolder)
    {
        /// <summary>The move of <paramref name="from"/> to <paramref name="to"/>, full paths in the library.</summary>
        public static PathMove Of(LibraryPaths paths, string from, string to, bool isFolder)
        {
            from = Path.TrimEndingDirectorySeparator(Path.GetFullPath(from));
            to = Path.TrimEndingDirectorySeparator(Path.GetFullPath(to));
            var fromRelative = paths.ToRelative(from)
                ?? throw new ArgumentException("Not a path of the library.", nameof(from));
            var toRelative = paths.ToRelative(to)
                ?? throw new ArgumentException("Not a path of the library.", nameof(to));
            return new PathMove(from, to, fromRelative, toRelative, isFolder);
        }
    }
}
