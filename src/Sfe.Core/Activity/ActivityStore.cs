using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Activity;

/// <summary>
/// The activity's table (agents/docs/features/activity.md): its pages, newest first, read by keyset and kept as the
/// reader may see them; its lines following folders SFE renames or moves; and its pruning by age and count.
/// </summary>
public sealed class ActivityStore(
    IDbContextFactory<SfeDbContext> dbFactory,
    IOptionsMonitor<SfeOptions> options,
    TimeProvider clock,
    ILogger<ActivityStore> logger
)
{
    /// <summary>The most lines a space keeps (the newest); pruning removes the others.</summary>
    public const int MaxEntries = 50_000;

    /// <summary>The most lines a page holds.</summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// The most lines one page reads before it answers, even short: lines the reader may not see are skipped, and a
    /// request never reads more than this however few the reader sees.
    /// </summary>
    public const int MaxRead = 1000;

    /// <summary>Longer than any path: what <c>SUBSTRING</c> keeps of the end of a path (the rest of it).</summary>
    private const int PathRest = 32767;

    /// <summary>
    /// A page of <paramref name="query"/>: each line read turned by <paramref name="view"/> into what the reader sees
    /// of it, or null when the reader may not see it. Reads by key, in rounds, at most <see cref="MaxRead"/> lines.
    /// </summary>
    public async Task<ActivityPage<T>> PageAsync<T>(
        ActivityQuery query,
        Func<ActivityEntry, T?> view,
        CancellationToken cancellationToken
    )
        where T : class
    {
        var take = Math.Clamp(query.Take, 1, MaxPageSize);
        var round = Math.Min(take * 2, 200);
        var kept = new List<T>();
        var before = query.Before;
        var read = 0;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        while (kept.Count < take && read < MaxRead)
        {
            var rows = await Lines(db, query, before).Take(round).ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                before = new ActivityCursor(row.At, row.Id);
                read++;
                if (view(row) is { } seen)
                    kept.Add(seen);
                if (kept.Count == take)
                    break;
            }
            if (rows.Count < round && kept.Count < take)
                return new ActivityPage<T>(kept, null);
        }
        return new ActivityPage<T>(kept, before?.ToString());
    }

    /// <summary>
    /// The lines of <paramref name="from"/> (a folder SFE renamed or moved; full path) and of the folders below it take
    /// its new path, <paramref name="to"/>, so that they still open where it is and its rules decide who sees them.
    /// </summary>
    public async Task FollowAsync(string from, string to, CancellationToken cancellationToken)
    {
        var cut = from.Length;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var moved = await db
            .ActivityEntries.Where(SearchPredicateBuilder.InTree<ActivityEntry>(db, a => a.Folder, from))
            .ExecuteUpdateAsync(
                s => s.SetProperty(a => a.Folder, a => to + a.Folder.Substring(cut, PathRest)),
                cancellationToken
            );
        moved += await db
            .ActivityEntries.Where(a => a.FromFolder != null)
            .Where(SearchPredicateBuilder.InTree<ActivityEntry>(db, a => a.FromFolder!, from))
            .ExecuteUpdateAsync(
                s => s.SetProperty(a => a.FromFolder, a => to + a.FromFolder!.Substring(cut, PathRest)),
                cancellationToken
            );
        if (moved > 0)
            logger.LogDebug("{Count} lines of the activity follow {From} to {To}", moved, from, to);
    }

    /// <summary>
    /// Removes the lines older than the space keeps them (<c>files.activity.retentionDays</c>) and those beyond the
    /// newest <see cref="MaxEntries"/>; how many.
    /// </summary>
    public Task<int> PruneAsync(CancellationToken cancellationToken) => PruneAsync(MaxEntries, cancellationToken);

    /// <summary>
    /// As <see cref="PruneAsync(CancellationToken)"/>, keeping <paramref name="maxEntries"/> (tests).
    /// </summary>
    internal async Task<int> PruneAsync(int maxEntries, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var removed = 0;
        if (options.CurrentValue.Files.Activity.RetentionDays is var days and > 0)
        {
            var oldest = clock.GetUtcNow().UtcDateTime.AddDays(-days);
            removed += await db.ActivityEntries.Where(a => a.At < oldest).ExecuteDeleteAsync(cancellationToken);
        }
        var edge = await db
            .ActivityEntries.OrderByDescending(a => a.At)
            .ThenByDescending(a => a.Id)
            .Skip(maxEntries)
            .Select(a => new { a.At, a.Id })
            .FirstOrDefaultAsync(cancellationToken);
        if (edge is not null)
        {
            removed += await db
                .ActivityEntries.Where(a => a.At < edge.At || (a.At == edge.At && a.Id <= edge.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }
        return removed;
    }

    private static IQueryable<ActivityEntry> Lines(SfeDbContext db, ActivityQuery query, ActivityCursor? before)
    {
        var rows = db.ActivityEntries.AsNoTracking();
        if (query.Folder is { } folder)
            rows = rows.Where(SearchPredicateBuilder.InTree<ActivityEntry>(db, a => a.Folder, folder));
        if (query.Kinds is { Count: > 0 } kinds)
            rows = rows.Where(a => kinds.Contains(a.Kind));
        if (before is { } cursor)
            rows = rows.Where(a => a.At < cursor.At || (a.At == cursor.At && a.Id < cursor.Id));
        return rows.OrderByDescending(a => a.At).ThenByDescending(a => a.Id);
    }
}
