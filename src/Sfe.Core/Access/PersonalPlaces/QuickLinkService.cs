using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Access.PersonalPlaces;

/// <summary>
/// The quick links of each user in each library: a short ordered list of folders, files and saved searches kept in the
/// sidebar. Links to folders and files are known by their path, compared as the host file system does
/// (<see cref="LibraryPaths.PathComparer"/>): one per path. Search links are known by their id: several may search
/// the same folder. Whether a path exists is the caller's business, which knows the library.
/// </summary>
public sealed class QuickLinkService(IDbContextFactory<AccessDbContext> dbFactory)
{
    /// <summary>
    /// A sidebar list, not a bookmark store: every list is read and checked on the disk at each page load.
    /// </summary>
    public const int MaxLinks = 100;

    /// <summary>The account's quick links in the library.</summary>
    public async Task<IReadOnlyList<QuickLinkEntry>> GetAsync(
        int userId,
        int tenantId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return [.. (await LoadAsync(db, userId, tenantId, cancellationToken)).Select(ToEntry)];
    }

    /// <summary>
    /// Adds <paramref name="links"/> before the link now at <paramref name="position"/> (null or past the end: at the
    /// end), in their order. Links already in the list (by id when one is given, else a folder's or file's by path)
    /// move there when a position is given, and stay where they are otherwise; their kind stays the one recorded. A
    /// search link without an id is always a new one.
    /// </summary>
    public async Task<(QuickLinkAddStatus Status, IReadOnlyList<QuickLinkEntry> Links)> AddAsync(
        int userId,
        int tenantId,
        IReadOnlyList<QuickLinkEntry> links,
        int? position,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await LoadAsync(db, userId, tenantId, cancellationToken);
        var wanted = Distinct(links);
        var added = wanted.Count(l => Find(rows, l) is null);
        if (added > 0 && rows.Count + added > MaxLinks)
            return (QuickLinkAddStatus.Full, [.. rows.Select(ToEntry)]);

        // The links moved, and the first link from `position` on that stays: the others go before it.
        var moved = position is null ? [] : wanted.Select(l => Find(rows, l)).OfType<QuickLink>().ToHashSet();
        var anchor = position is { } index
            ? rows.Skip(Math.Max(index, 0)).FirstOrDefault(r => !moved.Contains(r))
            : null;
        var placed = new List<QuickLink>();
        foreach (var link in wanted)
        {
            if (Find(rows, link) is { } existing)
            {
                if (!moved.Contains(existing))
                    continue;
                rows.Remove(existing);
                placed.Add(existing);
            }
            else
            {
                var row = NewRow(userId, tenantId, link);
                db.QuickLinks.Add(row);
                placed.Add(row);
            }
        }

        var at = anchor is null ? rows.Count : rows.IndexOf(anchor);
        rows.InsertRange(at, placed);
        Renumber(rows);
        await db.SaveChangesAsync(cancellationToken);
        return (QuickLinkAddStatus.Done, [.. rows.Select(ToEntry)]);
    }

    /// <summary>
    /// Removes the link to the folder or file <paramref name="path"/> (not the search links searching there); the list
    /// as it is afterwards.
    /// </summary>
    public Task<IReadOnlyList<QuickLinkEntry>> RemoveAsync(
        int userId,
        int tenantId,
        string path,
        CancellationToken cancellationToken = default
    ) => RemoveWhereAsync(userId, tenantId, r => IsPathLink(r, path), cancellationToken);

    /// <summary>Removes the link <paramref name="id"/>, of any kind; the list as it is afterwards.</summary>
    public Task<IReadOnlyList<QuickLinkEntry>> RemoveIdAsync(
        int userId,
        int tenantId,
        int id,
        CancellationToken cancellationToken = default
    ) => RemoveWhereAsync(userId, tenantId, r => r.Id == id, cancellationToken);

    /// <summary>
    /// Gives the search link <paramref name="id"/> the name <paramref name="name"/>; null when the list has no such
    /// search link, else the list as it is afterwards.
    /// </summary>
    public async Task<IReadOnlyList<QuickLinkEntry>?> RenameAsync(
        int userId,
        int tenantId,
        int id,
        string name,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await LoadAsync(db, userId, tenantId, cancellationToken);
        if (rows.FirstOrDefault(r => r.Id == id && r.Query is not null) is not { } row)
            return null;
        row.Name = name;
        await db.SaveChangesAsync(cancellationToken);
        return [.. rows.Select(ToEntry)];
    }

    private async Task<IReadOnlyList<QuickLinkEntry>> RemoveWhereAsync(
        int userId,
        int tenantId,
        Func<QuickLink, bool> match,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await LoadAsync(db, userId, tenantId, cancellationToken);
        var removed = rows.Where(match).ToList();
        if (removed.Count > 0)
        {
            db.QuickLinks.RemoveRange(removed);
            rows.RemoveAll(removed.Contains);
            Renumber(rows);
            await db.SaveChangesAsync(cancellationToken);
        }
        return [.. rows.Select(ToEntry)];
    }

    /// <summary>
    /// Every user's links to <paramref name="from"/> and to what is below it follow it to <paramref name="to"/> (a
    /// file or folder renamed or moved in the library; root-relative paths).
    /// </summary>
    /// <returns>Links changed.</returns>
    public async Task<int> MovePathsAsync(
        int tenantId,
        string from,
        string to,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // A hundred links per user at most: read the library's and compare as the host's file system does.
        var rows = (await db.QuickLinks.Where(l => l.TenantId == tenantId).ToListAsync(cancellationToken))
            .Where(l => FolderPolicy.IsSameOrBelow(l.Path, from) && from.Length > 0)
            .ToList();
        foreach (var row in rows)
            row.Path = to + row.Path[from.Length..];
        await db.SaveChangesAsync(cancellationToken);
        return rows.Count;
    }

    /// <summary>
    /// The user's rows in order, tracked; duplicate links to a folder or file left by two concurrent adds are dropped.
    /// </summary>
    private static async Task<List<QuickLink>> LoadAsync(
        AccessDbContext db,
        int userId,
        int tenantId,
        CancellationToken cancellationToken
    )
    {
        var rows = await db
            .QuickLinks.Where(l => l.UserId == userId && l.TenantId == tenantId)
            .OrderBy(l => l.Position)
            .ThenBy(l => l.Id)
            .ToListAsync(cancellationToken);
        var seen = new HashSet<string>(LibraryPaths.PathComparer);
        var duplicates = rows.Where(r => r.Query is null && !seen.Add(r.Path)).ToList();
        if (duplicates.Count > 0)
        {
            db.QuickLinks.RemoveRange(duplicates);
            rows.RemoveAll(duplicates.Contains);
        }
        return rows;
    }

    /// <summary>The links asked once each: ids once, paths of folders and files once, new search links all.</summary>
    private static List<QuickLinkEntry> Distinct(IReadOnlyList<QuickLinkEntry> links)
    {
        var ids = new HashSet<int>();
        var paths = new HashSet<string>(LibraryPaths.PathComparer);
        return
        [
            .. links.Where(l =>
                l.Id > 0 ? ids.Add(l.Id)
                : l.Search is null ? paths.Add(l.Path)
                : true
            ),
        ];
    }

    /// <summary>The row of <paramref name="link"/> when the list has it already (by id, else by a path's link).</summary>
    private static QuickLink? Find(List<QuickLink> rows, QuickLinkEntry link) =>
        link.Id > 0 ? rows.FirstOrDefault(r => r.Id == link.Id)
        : link.Search is null ? rows.FirstOrDefault(r => IsPathLink(r, link.Path))
        : null;

    private static bool IsPathLink(QuickLink row, string path) =>
        row.Query is null && LibraryPaths.PathComparer.Equals(row.Path, path);

    private static QuickLink NewRow(int userId, int tenantId, QuickLinkEntry link) =>
        new()
        {
            UserId = userId,
            TenantId = tenantId,
            Path = link.Path,
            IsFolder = link.IsFolder || link.Search is not null,
            Query = link.Search?.Query,
            Name = link.Search?.Name,
            Sort = link.Search?.Order?.Field.ToString(),
            Descending = link.Search?.Order is { Descending: true } ? true : null,
        };

    private static void Renumber(List<QuickLink> rows)
    {
        for (var i = 0; i < rows.Count; i++)
            rows[i].Position = i;
    }

    private static QuickLinkEntry ToEntry(QuickLink row) =>
        new(row.Path, row.IsFolder)
        {
            Id = row.Id,
            Search = row.Query is null ? null : new SavedSearch(row.Name ?? row.Query, row.Query, OrderOf(row)),
        };

    /// <summary>A search link's order; null for the default, or a field written by a later version.</summary>
    private static ListingOrder? OrderOf(QuickLink row) =>
        Enum.TryParse<SortField>(row.Sort, out var field) ? new ListingOrder(field, row.Descending == true) : null;
}
