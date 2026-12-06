using System.Linq.Expressions;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The predicates of <c>fav:</c>, <c>rating:</c> and <c>watched:</c> (<see cref="MarkFilter"/>). <c>fav:</c> and
/// <c>watched:</c> read the searching account's own favourites and playback: without an account (a visitor, an account
/// without the right), it has none, so <c>fav:yes</c> and <c>watched:yes</c> find nothing and their <c>no</c> every
/// file. <c>rating:</c> reads the file's rating, the same for everyone (<see cref="FileEntry.Rating"/>). Unrated files
/// never match a comparison (<c>rating:&lt;3</c>), as unknown durations don't; <c>-rating:&lt;3</c> finds them.
/// </summary>
internal static class SearchMarkTerms
{
    public static Expression<Func<T, bool>> Mark<T>(MarkFilter filter, SearchAccounts accounts)
        where T : class, ISearchableFile<T>
    {
        if (filter.Kind is MarkKind.Favourite or MarkKind.Watched)
        {
            var marked =
                filter.Kind == MarkKind.Favourite ? Favourite<T>(accounts.Favourites) : Watched<T>(accounts.Playback);
            return filter.Stars > 0 ? marked : SearchPredicateBuilder.Negate(marked);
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

    /// <summary>Files the account played to the end or marked as watched; none without an account.</summary>
    private static Expression<Func<T, bool>> Watched<T>(int? account)
        where T : class, ISearchableFile<T>
    {
        if (account is not { } user)
            return _ => false;
        return T.HasPlayback(p => p.UserId == user && p.Finished);
    }
}
