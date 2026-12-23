using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Access.PersonalPlaces;

/// <summary>
/// The order each account keeps for some folders of each library, whatever order it lists the other folders in
/// (<see cref="FolderOrder"/>, agents/docs/features/folder-order.md). One row per folder as the host compares paths
/// (case-insensitively on Windows): an account's rows are read and compared here, not by the database (SQLite's
/// <c>lower</c> knows ASCII only).
/// </summary>
public sealed class FolderOrderService(IDbContextFactory<AccessDbContext> dbFactory)
{
    /// <summary>
    /// The orders a folder can keep: a search's own (path, duration, resolution) are not folder orders.
    /// </summary>
    public static bool IsFolderSort(SortField sort) =>
        sort is SortField.Name or SortField.Modified or SortField.Size or SortField.Type;

    /// <summary>
    /// The order the account keeps for the folder <paramref name="path"/> (root-relative, normalised); null when it
    /// keeps none. A value written by another version that isn't a folder order reads as by name.
    /// </summary>
    public async Task<ListingOrder?> GetAsync(
        int userId,
        int tenantId,
        string path,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = Same(await RowsAsync(db, userId, tenantId, cancellationToken), path);
        return row is null ? null : OrderOf(row);
    }

    /// <summary>
    /// Keeps <paramref name="order"/> for the folder <paramref name="path"/> (root-relative, normalised).
    /// </summary>
    public async Task<ListingOrder> SetAsync(
        int userId,
        int tenantId,
        string path,
        ListingOrder order,
        CancellationToken cancellationToken = default
    )
    {
        if (!IsFolderSort(order.Field))
            throw new ArgumentException($"{order.Field} is not an order of a folder.", nameof(order));
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = Same(await RowsAsync(db, userId, tenantId, cancellationToken), path);
        if (row is null)
        {
            row = new FolderOrder
            {
                UserId = userId,
                TenantId = tenantId,
                Path = path,
            };
            db.FolderOrders.Add(row);
        }
        row.Sort = order.Field.ToString();
        row.Descending = order.Descending;
        await db.SaveChangesAsync(cancellationToken);
        return order;
    }

    /// <summary>Forgets the order of the folder <paramref name="path"/>: it is listed as the others again.</summary>
    public async Task ClearAsync(int userId, int tenantId, string path, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = (await RowsAsync(db, userId, tenantId, cancellationToken))
            .Where(row => string.Equals(row.Path, path, LibraryPaths.PathComparison))
            .ToList();
        db.FolderOrders.RemoveRange(rows);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The orders of <paramref name="from"/> and of the folders below it follow it to <paramref name="to"/> (a folder
    /// renamed or moved in the library; root-relative paths), for every account of the library.
    /// </summary>
    /// <returns>Orders changed.</returns>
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
        // The library's rows, compared here as the host's file system does (a rename is rare; home folders do the
        // same).
        var moved = (await db.FolderOrders.Where(o => o.TenantId == tenantId).ToListAsync(cancellationToken))
            .Where(o => FolderPolicy.IsSameOrBelow(o.Path, from))
            .ToList();
        foreach (var row in moved)
            row.Path = to + row.Path[from.Length..];
        await db.SaveChangesAsync(cancellationToken);
        return moved.Count;
    }

    /// <summary>The account's rows in the library (few: the folders it keeps an order for).</summary>
    private static Task<List<FolderOrder>> RowsAsync(
        AccessDbContext db,
        int userId,
        int tenantId,
        CancellationToken cancellationToken
    ) => db.FolderOrders.Where(o => o.UserId == userId && o.TenantId == tenantId).ToListAsync(cancellationToken);

    private static FolderOrder? Same(List<FolderOrder> rows, string path) =>
        rows.FirstOrDefault(row => string.Equals(row.Path, path, LibraryPaths.PathComparison));

    private static ListingOrder OrderOf(FolderOrder row) =>
        new(
            Enum.TryParse<SortField>(row.Sort, ignoreCase: true, out var sort) && IsFolderSort(sort)
                ? sort
                : SortField.Name,
            row.Descending
        );
}
