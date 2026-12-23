using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// How far each account played the library's video and audio files, and read its PDFs and books
/// (agents/docs/features/watched-and-resume.md): kept on the index's rows, so a file not indexed yet is indexed (its
/// folder only) first, as for favourites.
/// </summary>
public sealed class PlaybackService(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    MarkTargets targets,
    TimeProvider clock
)
{
    private const string Unindexable = "So SFE can't remember how far it was played.";

    /// <summary>
    /// Keeps where the account <paramref name="userId"/> is in a file. Not written when the last report of the same
    /// file came less than <see cref="PlaybackRules.MinInterval"/> before, unless it finishes the file; a finished file
    /// stays finished.
    /// </summary>
    public async Task<MarkResult<PlaybackView>> ReportAsync(
        int userId,
        PlaybackReport report,
        CancellationToken cancellationToken = default
    )
    {
        var (files, errors) = await targets.IndexAsync([report.Path], cancellationToken, Unindexable);
        if (files is not [var (_, fileId)])
            return new MarkResult<PlaybackView>(null, errors);

        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            try
            {
                var row = await WriteAsync(db, userId, fileId, report, cancellationToken);
                return new MarkResult<PlaybackView>([View(targets.Relative(files[0].FullPath), row)]);
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Another report of the account added the row at the same time: read it again.
            }
        }
    }

    /// <summary>Marks files as watched for the account, or forgets how far it played them.</summary>
    public async Task<MarkResult<PlaybackView>> SetWatchedAsync(
        int userId,
        WatchedChange change,
        CancellationToken cancellationToken = default
    )
    {
        var (files, errors) = await targets.IndexAsync(change.Paths, cancellationToken, Unindexable);
        if (files is null)
            return new MarkResult<PlaybackView>(null, errors);

        var ids = files.Select(f => f.Id).ToList();
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            try
            {
                var rows = change.Watched
                    ? await PlaybackRows.SetWatchedAsync(db, userId, ids, Now, cancellationToken)
                    : await PlaybackRows.ForgetAsync(db, userId, ids, cancellationToken);
                return new MarkResult<PlaybackView>([
                    .. files.Select(f =>
                        rows.TryGetValue(f.Id, out var row)
                            ? View(targets.Relative(f.FullPath), row)
                            : new PlaybackView(targets.Relative(f.FullPath), 0, null, false)
                    ),
                ]);
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // A report of the account added one of the rows at the same time: read them again.
            }
        }
    }

    /// <summary>
    /// The items with how far the account played them, read in one query; those it never played as they were.
    /// </summary>
    public async Task<IReadOnlyList<LibraryItem>> AttachAsync(
        int userId,
        IReadOnlyList<LibraryItem> items,
        CancellationToken cancellationToken = default
    )
    {
        var byFullName = new Dictionary<string, int>(LibraryPaths.PathComparer);
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].Kind != ItemKind.Directory && paths.TryResolve(items[i].Path, out var fullPath))
                byFullName[fullPath] = i;
        }
        if (byFullName.Count == 0)
            return items;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var names = byFullName.Keys.ToList();
        var states = await db
            .PlaybackStates.Where(p => p.UserId == userId && names.Contains(p.File!.FullName))
            .Select(p => new
            {
                p.File!.FullName,
                p.Position,
                p.Duration,
                p.Finished,
                p.Place,
            })
            .ToListAsync(cancellationToken);
        var result = items.ToList();
        foreach (var state in states)
        {
            if (!byFullName.TryGetValue(state.FullName, out var index))
                continue;
            var summary = new PlaybackSummary(state.Position, state.Duration, state.Finished, state.Place);
            result[index] = result[index] with { Playback = summary };
        }
        return result;
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>The row after the report: written, or as it was when the report came too soon after the last.</summary>
    private async Task<PlaybackState> WriteAsync(
        SfeDbContext db,
        int userId,
        int fileId,
        PlaybackReport report,
        CancellationToken cancellationToken
    )
    {
        var row = await db.PlaybackStates.FirstOrDefaultAsync(
            p => p.FileId == fileId && p.UserId == userId,
            cancellationToken
        );
        var file = await db
            .Files.Where(f => f.Id == fileId)
            .Select(f => new { f.Extension, f.Duration })
            .FirstAsync(cancellationToken);
        var document = PlaybackRules.IsDocument(file.Extension);
        var duration = report.Duration is > 0 ? report.Duration : row?.Duration;
        // A document's length is the reader's (pages, or 100 for a book); a length of 0 is one the index couldn't read.
        if (!document)
            duration ??= file.Duration;
        if (duration is not > 0)
            duration = null;
        var position = duration is { } length ? Math.Min(report.Position, length) : report.Position;
        var finished =
            report.Ended
            || (document ? PlaybackRules.IsRead(position, duration) : PlaybackRules.IsFinished(position, duration));
        var now = Now;
        if (row is not null && (row.Finished || !finished) && now - row.UpdatedAt < PlaybackRules.MinInterval)
            return row;

        if (row is null)
        {
            row = new PlaybackState { FileId = fileId, UserId = userId };
            db.PlaybackStates.Add(row);
        }
        row.Position = position;
        row.Duration = duration;
        row.Place = document ? report.Place : null;
        row.Finished = row.Finished || finished;
        row.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    private static PlaybackView View(string path, PlaybackState row) =>
        new(path, row.Position, row.Duration, row.Finished, row.Place);
}
