using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// Each account's favourites among the library's files (agents/docs/features/favourites-and-ratings.md): kept on the
/// index's rows, so a file not indexed yet is indexed (its folder only) before it becomes one.
/// </summary>
public sealed class FavouriteService(IDbContextFactory<SfeDbContext> dbFactory, LibraryPaths paths, MarkTargets targets)
{
    /// <summary>Adds files to the favourites of the account <paramref name="userId"/>, or takes them out.</summary>
    public async Task<MarkResult<FavouriteView>> SetAsync(
        int userId,
        FavouriteChange change,
        CancellationToken cancellationToken = default
    )
    {
        var (files, errors) = await targets.IndexAsync(change.Paths, cancellationToken);
        if (files is null)
            return new MarkResult<FavouriteView>(null, errors);

        await ApplyAsync(userId, [.. files.Select(f => f.Id)], change.Favourite, cancellationToken);
        return new MarkResult<FavouriteView>([
            .. files.Select(f => new FavouriteView(targets.Relative(f.FullPath), change.Favourite)),
        ]);
    }

    /// <summary>
    /// The files among <paramref name="items"/> that are the account's favourites, marked so, read in one query; the
    /// others as they were.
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
        var favourites = await db
            .FileMarks.Where(m => m.UserId == userId && names.Contains(m.File!.FullName))
            .Select(m => m.File!.FullName)
            .ToListAsync(cancellationToken);
        var result = items.ToList();
        foreach (var fullName in favourites)
        {
            if (byFullName.TryGetValue(fullName, out var index))
                result[index] = result[index] with { Favourite = true };
        }
        return result;
    }

    /// <summary>
    /// Writes the change; a second attempt when another request of the account added one of the files first.
    /// </summary>
    private async Task ApplyAsync(int userId, List<int> fileIds, bool favourite, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            try
            {
                await FavouriteRows.ApplyAsync(db, userId, fileIds, favourite, cancellationToken);
                return;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Another request of the account added one of the files at the same time: read its rows again.
            }
        }
    }
}
