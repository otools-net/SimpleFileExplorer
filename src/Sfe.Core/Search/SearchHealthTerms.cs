using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The predicates of the <c>health:</c> terms (<see cref="HealthFilter"/>). Each is true or false for every file,
/// unknown values included, so that <c>-health:…</c> finds exactly the other files.
/// </summary>
internal static class SearchHealthTerms
{
    public static Expression<Func<T, bool>> Health<T>(HealthFilter filter, MediaKinds? kinds)
        where T : class, ISearchableFile<T> =>
        filter.Check switch
        {
            HealthCheck.Temporary => Temporary<T>(),
            HealthCheck.Broken => Broken<T>(kinds),
            HealthCheck.BadExtension => T.HasHealthFlag(FileHealthFlags.ExtensionMismatch),
            _ => T.HasHealthFlag(FileHealthFlags.RefusedName),
        };

    /// <summary>Whole names (name and extension) matching one of <see cref="JunkNames.Patterns"/>.</summary>
    private static Expression<Func<T, bool>> Temporary<T>()
        where T : class, ISearchableFile<T> =>
        JunkNames
            .Patterns.Select(pattern =>
                (Expression<Func<T, bool>>)(
                    f => EF.Functions.Like(f.Name + f.Extension, pattern, SearchPredicateBuilder.LikeEscape)
                )
            )
            .Aggregate(SearchPredicateBuilder.Or);

    /// <summary>
    /// Pictures whose size could not be read (width 0), videos and audio files whose length could not (duration 0):
    /// the scan tried and failed. Not read yet (null) is not broken.
    /// </summary>
    private static Expression<Func<T, bool>> Broken<T>(MediaKinds? kinds)
        where T : class, ISearchableFile<T>
    {
        if (kinds is null)
            return _ => false;

        Expression<Func<T, bool>> noSize = f => f.Width != null && f.Width == 0;
        Expression<Func<T, bool>> noLength = f => f.Duration != null && f.Duration == 0;
        var pictures = SearchPredicateBuilder.And(SearchPredicateBuilder.HasExtension<T>(kinds.Images), noSize);
        var playable = SearchPredicateBuilder.And(
            SearchPredicateBuilder.HasExtension<T>([.. kinds.Videos, .. kinds.Audio]),
            noLength
        );
        return SearchPredicateBuilder.Or(pictures, playable);
    }
}
