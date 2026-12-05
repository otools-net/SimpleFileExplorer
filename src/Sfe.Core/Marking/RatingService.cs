using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// The ratings of the library's files, one per file for the whole space (<see cref="FileEntry.Rating"/>,
/// agents/docs/features/favourites-and-ratings.md): a file not indexed yet is indexed (its folder only) first.
/// </summary>
public sealed class RatingService(IDbContextFactory<SfeDbContext> dbFactory, MarkTargets targets)
{
    /// <summary>Gives files a rating, or takes it away.</summary>
    public async Task<MarkResult<RatingView>> SetAsync(
        RatingChange change,
        CancellationToken cancellationToken = default
    )
    {
        if (change.Rating is < 0 or > FileEntry.MaxRating)
        {
            return new MarkResult<RatingView>(
                null,
                MarkTargets.Error(
                    "rating",
                    $"A rating is a number of stars from 1 to {FileEntry.MaxRating}, or 0 to take the rating away."
                )
            );
        }

        var (files, errors) = await targets.IndexAsync(change.Paths, cancellationToken);
        if (files is null)
            return new MarkResult<RatingView>(null, errors);

        int? rating = change.Rating > 0 ? change.Rating : null;
        var fileIds = files.Select(f => f.Id).ToList();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .Files.Where(f => fileIds.Contains(f.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.Rating, rating), cancellationToken);
        return new MarkResult<RatingView>([.. files.Select(f => new RatingView(targets.Relative(f.FullPath), rating))]);
    }
}
