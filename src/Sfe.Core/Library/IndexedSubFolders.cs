using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>
/// What the index knows of folders the folder tree couldn't tell by a look at their first entries: whether they hold
/// folders (agents/docs/features/folder-tree.md).
/// </summary>
public sealed class IndexedSubFolders(IDbContextFactory<SfeDbContext> dbFactory)
{
    /// <summary>
    /// For each folder of <paramref name="fullPaths"/> the index holds, whether it holds indexed folders; the folders
    /// it doesn't hold (not scanned, excluded) are left out.
    /// </summary>
    /// <remarks>One query by the unique index of full paths, and the parent index for each one found.</remarks>
    public async Task<IReadOnlyDictionary<string, bool>> HoldFoldersAsync(
        IReadOnlyCollection<string> fullPaths,
        CancellationToken cancellationToken = default
    )
    {
        if (fullPaths.Count == 0)
            return new Dictionary<string, bool>();
        var keys = fullPaths.ToArray();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var known = await db
            .Directories.AsNoTracking()
            .Where(d => keys.Contains(d.FullName))
            .Select(d => new { d.FullName, Holds = db.Directories.Any(c => c.ParentId == d.Id) })
            .ToListAsync(cancellationToken);
        return known
            .DistinctBy(k => k.FullName, Paths.LibraryPaths.PathComparer)
            .ToDictionary(k => k.FullName, k => k.Holds, Paths.LibraryPaths.PathComparer);
    }
}
