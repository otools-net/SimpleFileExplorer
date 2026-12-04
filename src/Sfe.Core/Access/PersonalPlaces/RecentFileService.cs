using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Access.PersonalPlaces;

/// <summary>
/// The files each account opened lately in each library (the dashboard's Recent files): newest first, at most
/// <see cref="MaxFiles"/>. Paths are compared as the host file system does (<see cref="LibraryPaths.PathComparer"/>);
/// whether they exist is the caller's business, which knows the library.
/// </summary>
public sealed class RecentFileService(IDbContextFactory<AccessDbContext> dbFactory, TimeProvider clock)
{
    /// <summary>The files kept per account and library: the oldest go when a new one is opened.</summary>
    public const int MaxFiles = 50;

    /// <summary>The account's recent files in the library, the last opened first.</summary>
    public async Task<IReadOnlyList<RecentFileEntry>> GetAsync(
        int userId,
        int tenantId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await LoadAsync(db, userId, tenantId, cancellationToken);
        // Two records of one new file at once leave two rows until the next record: the newer is the one shown.
        return [.. rows.DistinctBy(r => r.Path, LibraryPaths.PathComparer).Select(ToEntry)];
    }

    /// <summary>
    /// <paramref name="path"/> was opened now: it goes first (once, however often it was opened), and what is past
    /// <see cref="MaxFiles"/> goes.
    /// </summary>
    /// <remarks>
    /// Records of one account run at once (two devices, the web client's parallel requests): each moves, adds and
    /// deletes rows by statements that don't mind a row another record has just changed or deleted. Two records of
    /// one new file can each add a row: the next record deletes the older, and listings skip it until then.
    /// </remarks>
    public async Task RecordAsync(int userId, int tenantId, string path, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await LoadAsync(db, userId, tenantId, cancellationToken);
        var now = OpenedNow(rows);
        var existing = rows.FirstOrDefault(r => LibraryPaths.PathComparer.Equals(r.Path, path));
        if (existing is null || !await MoveUpAsync(db, existing.Id, now, cancellationToken))
        {
            db.RecentFiles.Add(
                new RecentFile
                {
                    UserId = userId,
                    TenantId = tenantId,
                    Path = path,
                    OpenedAt = now,
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }

        var stale = StaleIds(rows, existing, path);
        if (stale.Count > 0)
            await db.RecentFiles.Where(r => stale.Contains(r.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Gives the row the time it was opened again; false when another record has deleted it since.</summary>
    private static async Task<bool> MoveUpAsync(
        AccessDbContext db,
        int id,
        DateTime openedAt,
        CancellationToken cancellationToken
    ) =>
        await db
            .RecentFiles.Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.OpenedAt, openedAt), cancellationToken) > 0;

    /// <summary>
    /// The rows to delete once <paramref name="path"/> is first: the other rows of that path and of any path listed
    /// twice, and those past <see cref="MaxFiles"/>.
    /// </summary>
    private static List<int> StaleIds(List<RecentFile> rows, RecentFile? existing, string path)
    {
        var seen = new HashSet<string>(LibraryPaths.PathComparer) { path };
        var kept = 1;
        return [.. rows.Where(r => r != existing && (!seen.Add(r.Path) || ++kept > MaxFiles)).Select(r => r.Id)];
    }

    /// <summary>
    /// The time a file opened now is given: after the account's newest (by a microsecond, what PostgreSQL keeps) when
    /// the clock went back since (a time sync), so the file just opened still comes first.
    /// </summary>
    private DateTime OpenedNow(List<RecentFile> rows)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (rows.Count > 0 && now <= rows[0].OpenedAt)
            return rows[0].OpenedAt.AddTicks(TimeSpan.TicksPerMicrosecond);
        return now;
    }

    /// <summary>Forgets the account's recent files in the library.</summary>
    public async Task ClearAsync(int userId, int tenantId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .RecentFiles.Where(r => r.UserId == userId && r.TenantId == tenantId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Every account's recent files at <paramref name="from"/> and below it follow it to <paramref name="to"/> (a file
    /// or folder renamed or moved in the library; root-relative paths).
    /// </summary>
    /// <returns>Rows changed.</returns>
    public async Task<int> MovePathsAsync(
        int tenantId,
        string from,
        string to,
        CancellationToken cancellationToken = default
    )
    {
        if (from.Length == 0)
            return 0;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Fifty rows per account at most: read the library's and compare as the host's file system does.
        var rows = (await db.RecentFiles.Where(r => r.TenantId == tenantId).ToListAsync(cancellationToken))
            .Where(r => FolderPolicy.IsSameOrBelow(r.Path, from))
            .ToList();
        foreach (var row in rows)
            row.Path = to + row.Path[from.Length..];
        await db.SaveChangesAsync(cancellationToken);
        return rows.Count;
    }

    /// <summary>The account's rows, newest first (not tracked: records change them by statements).</summary>
    private static Task<List<RecentFile>> LoadAsync(
        AccessDbContext db,
        int userId,
        int tenantId,
        CancellationToken cancellationToken
    ) =>
        db
            .RecentFiles.AsNoTracking()
            .Where(r => r.UserId == userId && r.TenantId == tenantId)
            .OrderByDescending(r => r.OpenedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);

    private static RecentFileEntry ToEntry(RecentFile row) =>
        new(row.Path, DateTime.SpecifyKind(row.OpenedAt, DateTimeKind.Utc));
}
