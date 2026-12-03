using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// The longest full path the index keeps (<see cref="SfeDbContext.PathLengthLimit"/>), for the library's file jobs: an
/// item refused when its files' paths would pass it, an extraction told it.
/// </summary>
public sealed class IndexPathLength(IDbContextFactory<SfeDbContext> dbFactory)
{
    /// <summary>The index's limit of a full path, in characters; null when it has none.</summary>
    internal async Task<int?> LimitAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return db.PathLengthLimit;
    }

    /// <summary>
    /// Why <paramref name="full"/> can't go where its paths grow by <paramref name="growth"/> characters: the longest
    /// indexed path below it would pass the limit; null when it can.
    /// </summary>
    internal async Task<string?> TooLongAsync(string full, int growth, CancellationToken cancellationToken)
    {
        if (growth <= 0)
            return null;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (db.PathLengthLimit is not { } limit)
            return null;
        var longest = Math.Max(
            await db
                .Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, full))
                .MaxAsync(f => (int?)f.FullName.Length, cancellationToken)
                ?? 0,
            await db
                .Directories.Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, full))
                .MaxAsync(d => (int?)d.FullName.Length, cancellationToken)
                ?? 0
        );
        return longest > 0 && longest + growth > limit
            ? $"“{Path.GetFileName(full)}” can't go there: the full paths of some files would pass the {limit} "
                + $"characters the index can keep."
            : null;
    }
}
