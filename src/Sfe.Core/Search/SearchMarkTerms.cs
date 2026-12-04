using System.Linq.Expressions;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The predicates of <c>fav:</c> and <c>rating:</c> (<see cref="MarkFilter"/>): the searching account's own marks only.
/// Without an account (a visitor, an account without the right), it has none: <c>fav:yes</c> and <c>rating:4</c>
/// find nothing, <c>fav:no</c> and <c>rating:none</c> every file. Unrated files never match a comparison
/// (<c>rating:&lt;3</c>), as unknown durations don't; <c>-rating:&lt;3</c> finds them.
/// </summary>
internal static class SearchMarkTerms
{
    public static Expression<Func<T, bool>> Mark<T>(MarkFilter filter, int? account)
        where T : class, ISearchableFile<T>
    {
        if (filter.Favourite)
        {
            var isFavourite = Marked<T>(account, m => m.Favourite);
            return filter.Stars > 0 ? isFavourite : SearchPredicateBuilder.Negate(isFavourite);
        }

        if (filter is { Comparison: SizeComparison.Equal, Stars: 0 })
            return SearchPredicateBuilder.Negate(Marked<T>(account, m => m.Rating != null));
        return Marked<T>(account, Rated(filter.Comparison, filter.Stars));
    }

    private static Expression<Func<FileMark, bool>> Rated(SizeComparison comparison, int stars) =>
        comparison switch
        {
            SizeComparison.LessThan => m => m.Rating != null && m.Rating < stars,
            SizeComparison.LessThanOrEqual => m => m.Rating != null && m.Rating <= stars,
            SizeComparison.GreaterThan => m => m.Rating > stars,
            SizeComparison.GreaterThanOrEqual => m => m.Rating >= stars,
            _ => m => m.Rating == stars,
        };

    /// <summary>Files the account marked so that <paramref name="mark"/> holds; none without an account.</summary>
    private static Expression<Func<T, bool>> Marked<T>(int? account, Expression<Func<FileMark, bool>> mark)
        where T : class, ISearchableFile<T>
    {
        if (account is not { } user)
            return _ => false;
        Expression<Func<FileMark, bool>> own = m => m.UserId == user;
        return T.HasMark(SearchPredicateBuilder.And(own, mark));
    }
}
