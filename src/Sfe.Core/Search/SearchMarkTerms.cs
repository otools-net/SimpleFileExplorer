using System.Linq.Expressions;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The predicates of <c>fav:</c> and <c>rating:</c> (<see cref="MarkFilter"/>). <c>fav:</c> reads the searching
/// account's own favourites: without an account (a visitor, an account without the right), it has none, so
/// <c>fav:yes</c> finds nothing and <c>fav:no</c> every file. <c>rating:</c> reads the file's rating, the same for
/// everyone (<see cref="FileEntry.Rating"/>). Unrated files never match a comparison (<c>rating:&lt;3</c>), as unknown
/// durations don't; <c>-rating:&lt;3</c> finds them.
/// </summary>
internal static class SearchMarkTerms
{
    public static Expression<Func<T, bool>> Mark<T>(MarkFilter filter, int? account)
        where T : class, ISearchableFile<T>
    {
        if (filter.Favourite)
        {
            var isFavourite = Favourite<T>(account);
            return filter.Stars > 0 ? isFavourite : SearchPredicateBuilder.Negate(isFavourite);
        }

        if (filter is { Comparison: SizeComparison.Equal, Stars: 0 })
            return SearchPredicateBuilder.Negate(T.IsRated);
        return T.RatedAs(filter.Comparison, filter.Stars);
    }

    /// <summary>Files among the account's favourites; none without an account.</summary>
    private static Expression<Func<T, bool>> Favourite<T>(int? account)
        where T : class, ISearchableFile<T>
    {
        if (account is not { } user)
            return _ => false;
        return T.HasMark(m => m.UserId == user);
    }
}
