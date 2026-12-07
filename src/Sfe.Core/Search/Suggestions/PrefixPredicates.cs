using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Search.Suggestions;

/// <summary>
/// "The column starts with this text", ignoring case, written so that the column's index finds the rows: what the
/// suggestions of the search box read (<see cref="SearchSuggestionService"/>), never a scan of the index.
/// </summary>
/// <remarks>
/// SQLite and SQL Server seek their index on <c>LIKE 'text%'</c> (SQLite: the column is <c>NOCASE</c>, the escape
/// character ASCII). PostgreSQL's <c>LIKE</c> becomes an <c>ILIKE</c> that no index helps (<see cref="PostgresLike"/>):
/// the rows from the text up to the text and U+FFFF, which ICU sorts after every other character, are read on the
/// column's index first, as <see cref="SearchPredicateBuilder.InTree{T}"/> does for paths.
/// </remarks>
internal static class PrefixPredicates
{
    /// <summary>
    /// The rows whose <paramref name="column"/> (never null there) starts with <paramref name="prefix"/>.
    /// </summary>
    public static Expression<Func<T, bool>> StartsWith<T>(
        SfeDbContext db,
        Expression<Func<T, string>> column,
        string prefix
    )
    {
        var test = db.Database.IsNpgsql() ? PostgresPrefix(prefix) : LikePrefix(prefix);
        var body = new ParameterReplacer(test.Parameters[0], column.Body).Visit(test.Body);
        return Expression.Lambda<Func<T, bool>>(body, column.Parameters);
    }

    /// <summary>
    /// The rows whose <paramref name="column"/> sorts after <paramref name="value"/> by the column's collation (so
    /// another case of it is not after it).
    /// </summary>
    public static Expression<Func<T, bool>> After<T>(Expression<Func<T, string>> column, string value)
    {
        Expression<Func<string, bool>> test = v => string.Compare(v, value) > 0;
        var body = new ParameterReplacer(test.Parameters[0], column.Body).Visit(test.Body);
        return Expression.Lambda<Func<T, bool>>(body, column.Parameters);
    }

    private static Expression<Func<string, bool>> LikePrefix(string prefix)
    {
        var pattern = SearchPredicateBuilder.EscapeLike(prefix) + "%";
        return value => EF.Functions.Like(value, pattern, SearchPredicateBuilder.LikeEscape);
    }

    private static Expression<Func<string, bool>> PostgresPrefix(string prefix)
    {
        var pattern = SearchPredicateBuilder.EscapeLike(prefix) + "%";
        var end = prefix + '￿';
        return value =>
            string.Compare(value, prefix) >= 0
            && string.Compare(value, end) < 0
            && EF.Functions.Like(value, pattern, SearchPredicateBuilder.LikeEscape);
    }

    private sealed class ParameterReplacer(ParameterExpression from, Expression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == from ? to : base.VisitParameter(node);
    }
}
