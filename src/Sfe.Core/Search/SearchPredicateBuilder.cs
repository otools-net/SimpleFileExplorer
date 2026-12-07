using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// Translates a <see cref="SearchQuery"/> into an EF Core predicate over the files of an index: the library's
/// (<see cref="FileEntry"/>) or a connection's (<see cref="RemoteFile"/>), through
/// <see cref="ISearchableFile{TSelf}"/>.
/// </summary>
public static class SearchPredicateBuilder
{
    /// <summary>The escape character of the <c>LIKE</c> patterns the search builds.</summary>
    public const string LikeEscape = "\\";

    /// <summary>The predicate of <paramref name="query"/>: a file matches when it matches one of its groups.</summary>
    /// <param name="query">The parsed search; an empty one matches every file.</param>
    /// <param name="resolveTag">
    /// Ids of the tags a tag term refers to, including the tags inheriting from them. Without it, tag terms match
    /// nothing.
    /// </param>
    /// <param name="highResolution">What <c>r:hr</c> and <c>r:lr</c> compare with; without it, they match
    /// nothing.</param>
    /// <param name="kinds">What <c>type:</c> compares with; without it, type terms match nothing.</param>
    /// <param name="accounts">Whose favourites <c>fav:</c> and playback <c>watched:</c> read; without them, nobody's
    /// (<see cref="SearchMarkTerms"/>).</param>
    public static Expression<Func<T, bool>> Build<T>(
        SearchQuery query,
        Func<string, IReadOnlyCollection<int>>? resolveTag = null,
        HighResolution? highResolution = null,
        MediaKinds? kinds = null,
        SearchAccounts accounts = default
    )
        where T : class, ISearchableFile<T>
    {
        if (query.IsEmpty)
            return _ => true;

        var context = new Context(resolveTag ?? (_ => []), highResolution, kinds, accounts);
        return query.Groups.Select(group => BuildGroup<T>(group, query.MatchFullPath, context)).Aggregate(Or);
    }

    private sealed record Context(
        Func<string, IReadOnlyCollection<int>> ResolveTag,
        HighResolution? HighResolution,
        MediaKinds? Kinds,
        SearchAccounts Accounts
    );

    /// <summary>Files with at least one of the tags.</summary>
    public static Expression<Func<T, bool>> HasAnyTag<T>(IReadOnlyCollection<int> tagIds)
        where T : class, ISearchableFile<T> => tagIds.Count == 0 ? _ => false : T.HasAnyTag(tagIds.ToArray());

    private static Expression<Func<T, bool>> Tag<T>(TagFilter filter, Func<string, IReadOnlyCollection<int>> resolveTag)
        where T : class, ISearchableFile<T>
    {
        var hasTag = filter.Name is null ? T.IsTagged : HasAnyTag<T>(resolveTag(filter.Name));
        return filter.Negated ? Negate(hasTag) : hasTag;
    }

    /// <summary>
    /// LIKE patterns matching a folder itself and everything below it. Drive roots ("V:\") keep their
    /// trailing separator, so it is only appended when missing.
    /// </summary>
    public static (string Self, string Descendants) TreePatterns(string directory)
    {
        var (self, prefix) = TreeBounds(directory);
        return (EscapeLike(self), EscapeLike(prefix) + "%");
    }

    /// <summary>
    /// Predicate matching rows whose path (selected by <paramref name="fullName"/>) is <paramref name="directory"/>
    /// or lies below it.
    /// </summary>
    /// <remarks>
    /// LIKE narrows the rows (and can use the index), but SQLite's LIKE ignores case whatever the column collation.
    /// The equality test that follows uses the column collation, which is case-sensitive on case-sensitive file
    /// systems, so "Movies" does not also match a sibling "movies" folder on Linux. PostgreSQL's LIKE can't use the
    /// index (nor run on a nondeterministic collation before 18): a range narrows the rows there
    /// (<see cref="PostgresTree"/>).
    /// </remarks>
    public static Expression<Func<T, bool>> InTree<T>(
        SfeDbContext db,
        Expression<Func<T, string>> fullName,
        string directory
    )
    {
        var test = db.Database.IsNpgsql() ? PostgresTree(directory) : LikeTree(directory);
        var body = new ParameterReplacer(test.Parameters[0], fullName.Body).Visit(test.Body);
        return Expression.Lambda<Func<T, bool>>(body, fullName.Parameters);
    }

    private static Expression<Func<string, bool>> LikeTree(string directory)
    {
        var (self, prefix) = TreeBounds(directory);
        var (selfPattern, nestedPattern) = TreePatterns(directory);
        var length = prefix.Length;
        return name =>
            (EF.Functions.Like(name, selfPattern, LikeEscape) || EF.Functions.Like(name, nestedPattern, LikeEscape))
            && (name == self || name.Substring(0, length) == prefix);
    }

    /// <summary>
    /// The folder itself, or the rows from the prefix up to the prefix and U+FFFF, which ICU sorts after every other
    /// character (whatever the separator: <c>\</c> sorts after <c>]</c> there), on the path index. The range holds
    /// what ICU's order puts there (another case, ignorable characters): an <c>ILIKE</c> (<see cref="PostgresLike"/>)
    /// and the start compared under the column's collation keep the rows below the folder.
    /// </summary>
    private static Expression<Func<string, bool>> PostgresTree(string directory)
    {
        var (self, prefix) = TreeBounds(directory);
        var (_, nestedPattern) = TreePatterns(directory);
        var end = prefix + '￿';
        var length = prefix.Length;
        return name =>
            name == self
            || (
                string.Compare(name, prefix) >= 0
                && string.Compare(name, end) < 0
                && EF.Functions.Like(name, nestedPattern, LikeEscape)
                && name.Substring(0, length) == prefix
            );
    }

    private static (string Self, string Prefix) TreeBounds(string directory)
    {
        var self = Path.TrimEndingDirectorySeparator(directory);
        var prefix = Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
        return (self, prefix);
    }

    /// <summary>Escapes LIKE wildcards so user input is matched literally.</summary>
    public static string EscapeLike(string value) =>
        value
            .Replace(LikeEscape, LikeEscape + LikeEscape)
            .Replace("%", LikeEscape + "%")
            .Replace("_", LikeEscape + "_")
            .Replace("[", LikeEscape + "[");

    private static Expression<Func<T, bool>> BuildGroup<T>(SearchGroup group, bool matchFullPath, Context context)
        where T : class, ISearchableFile<T>
    {
        var conditions = new List<Expression<Func<T, bool>>>();

        conditions.AddRange(group.Include.Select(term => Contains<T>(term, matchFullPath)));
        conditions.AddRange(group.Exclude.Select(term => Negate(Contains<T>(term, matchFullPath))));
        conditions.AddRange(group.Sizes.Select(Size<T>));
        conditions.AddRange(group.Dimensions.Select(Dimension<T>));
        conditions.AddRange(group.Durations.Select(Duration<T>));
        conditions.AddRange(group.Levels.Select(level => Level<T>(level, context.HighResolution)));
        if (group.Extensions.Count > 0)
            conditions.Add(group.Extensions.Select(Extension<T>).Aggregate(Or));
        if (group.Kinds.Count > 0)
            conditions.Add(group.Kinds.Select(kind => Kind<T>(kind, context.Kinds)).Aggregate(Or));
        conditions.AddRange(group.Tags.Select(tag => Tag<T>(tag, context.ResolveTag)));
        conditions.AddRange(group.Marks.Select(mark => SearchMarkTerms.Mark<T>(mark, context.Accounts)));
        conditions.AddRange(group.Health.Select(health => SearchHealthTerms.Health<T>(health, context.Kinds)));
        conditions.AddRange(group.Photos.Select(T.PhotoDetail));
        conditions.AddRange(group.Music.Select(T.MusicTag));
        conditions.AddRange(group.Notes.Select(T.Described));
        conditions.AddRange(
            group.ExcludedFilters.Select(excluded => Negate(BuildGroup<T>(excluded, matchFullPath, context)))
        );

        return conditions.Aggregate(And);
    }

    /// <summary>
    /// A video's or audio file's length compared to a number of seconds; 0 (not readable) and null (not read) never
    /// match.
    /// </summary>
    private static Expression<Func<T, bool>> Duration<T>(DurationFilter filter)
        where T : class, ISearchableFile<T>
    {
        var seconds = filter.Seconds;
        // Durations have fractions of a second: "=" is the same whole second, "about" anything rounding to the unit.
        var tolerance = filter.Comparison == SizeComparison.Equal ? 0.5 : filter.Tolerance;
        var min = seconds - tolerance;
        var max = seconds + tolerance;
        return filter.Comparison switch
        {
            SizeComparison.LessThan => f => f.Duration > 0 && f.Duration < seconds,
            SizeComparison.LessThanOrEqual => f => f.Duration > 0 && f.Duration <= seconds,
            SizeComparison.GreaterThan => f => f.Duration > 0 && f.Duration > seconds,
            SizeComparison.GreaterThanOrEqual => f => f.Duration > 0 && f.Duration >= seconds,
            SizeComparison.Equal => f => f.Duration > 0 && f.Duration >= min && f.Duration < max,
            _ => f => f.Duration > 0 && f.Duration >= min && f.Duration <= max,
        };
    }

    /// <summary>
    /// Images and videos whose shorter side reaches the threshold of their kind (both sides do), or known ones that
    /// don't; files whose resolution is not known are neither.
    /// </summary>
    private static Expression<Func<T, bool>> Level<T>(ResolutionLevel level, HighResolution? thresholds)
        where T : class, ISearchableFile<T>
    {
        if (thresholds is null)
            return _ => false;

        return new[]
        {
            (Extensions: thresholds.ImageExtensions, Pixels: thresholds.ImagePixels),
            (Extensions: thresholds.VideoExtensions, Pixels: thresholds.VideoPixels),
        }
            .Where(kind => kind.Extensions.Count > 0)
            .Select(kind =>
            {
                var pixels = kind.Pixels;
                Expression<Func<T, bool>> size =
                    level == ResolutionLevel.High
                        ? f => f.Width >= pixels && f.Height >= pixels
                        : f => f.Width > 0 && f.Height > 0 && (f.Width < pixels || f.Height < pixels);
                return And(HasExtension<T>(kind.Extensions), size);
            })
            .DefaultIfEmpty(f => false)
            .Aggregate(Or);
    }

    /// <summary>
    /// Files whose extension the listing classifies as <paramref name="kind"/>; "other" files have none of the media
    /// ones.
    /// </summary>
    private static Expression<Func<T, bool>> Kind<T>(ItemKind kind, MediaKinds? kinds)
        where T : class, ISearchableFile<T>
    {
        if (kinds is null)
            return _ => false;

        return kind switch
        {
            ItemKind.Image => HasExtension<T>(kinds.Images),
            ItemKind.Video => HasExtension<T>(kinds.Videos),
            ItemKind.Audio => HasExtension<T>(kinds.Audio),
            _ => Negate(HasExtension<T>([.. kinds.Images, .. kinds.Videos, .. kinds.Audio])),
        };
    }

    private static Expression<Func<T, bool>> Contains<T>(string term, bool matchFullPath)
        where T : class, ISearchableFile<T>
    {
        var pattern = "%" + EscapeLike(term) + "%";
        return matchFullPath
            ? f => EF.Functions.Like(f.FullName, pattern, LikeEscape)
            : f => EF.Functions.Like(f.Name, pattern, LikeEscape);
    }

    /// <summary>
    /// Files with one of <paramref name="extensions"/> (with or without the dot), compared like <c>e:</c>.
    /// </summary>
    internal static Expression<Func<T, bool>> HasExtension<T>(IEnumerable<string> extensions)
        where T : class, ISearchableFile<T> =>
        extensions.Select(e => Extension<T>("." + e.TrimStart('.'))).DefaultIfEmpty(f => false).Aggregate(Or);

    private static Expression<Func<T, bool>> Extension<T>(string extension)
        where T : class, ISearchableFile<T>
    {
        var pattern = EscapeLike(extension);
        return f => EF.Functions.Like(f.Extension, pattern, LikeEscape);
    }

    private static Expression<Func<T, bool>> Size<T>(SizeFilter filter)
        where T : class, ISearchableFile<T>
    {
        var bytes = filter.Bytes;
        var min = filter.Bytes - filter.Tolerance;
        var max = filter.Bytes + filter.Tolerance;
        return filter.Comparison switch
        {
            SizeComparison.Equal => f => f.Size == bytes,
            SizeComparison.LessThan => f => f.Size < bytes,
            SizeComparison.LessThanOrEqual => f => f.Size <= bytes,
            SizeComparison.GreaterThan => f => f.Size > bytes,
            SizeComparison.GreaterThanOrEqual => f => f.Size >= bytes,
            _ => f => f.Size >= min && f.Size <= max,
        };
    }

    /// <summary>A side compared to a number of pixels; 0 (not readable) and null (not read) never match.</summary>
    private static Expression<Func<T, bool>> Dimension<T>(DimensionFilter filter)
        where T : class, ISearchableFile<T>
    {
        var pixels = filter.Pixels;
        return (filter.Dimension, filter.Comparison) switch
        {
            (Search.Dimension.Width, SizeComparison.LessThan) => f => f.Width > 0 && f.Width < pixels,
            (Search.Dimension.Width, SizeComparison.LessThanOrEqual) => f => f.Width > 0 && f.Width <= pixels,
            (Search.Dimension.Width, SizeComparison.GreaterThan) => f => f.Width > pixels,
            (Search.Dimension.Width, SizeComparison.GreaterThanOrEqual) => f => f.Width > 0 && f.Width >= pixels,
            (Search.Dimension.Width, _) => f => f.Width > 0 && f.Width == pixels,
            (_, SizeComparison.LessThan) => f => f.Height > 0 && f.Height < pixels,
            (_, SizeComparison.LessThanOrEqual) => f => f.Height > 0 && f.Height <= pixels,
            (_, SizeComparison.GreaterThan) => f => f.Height > pixels,
            (_, SizeComparison.GreaterThanOrEqual) => f => f.Height > 0 && f.Height >= pixels,
            _ => f => f.Height > 0 && f.Height == pixels,
        };
    }

    internal static Expression<Func<T, bool>> Negate<T>(Expression<Func<T, bool>> predicate) =>
        Expression.Lambda<Func<T, bool>>(Expression.Not(predicate.Body), predicate.Parameters);

    internal static Expression<Func<T, bool>> And<T>(Expression<Func<T, bool>> left, Expression<Func<T, bool>> right) =>
        Combine(left, right, Expression.AndAlso);

    internal static Expression<Func<T, bool>> Or<T>(Expression<Func<T, bool>> left, Expression<Func<T, bool>> right) =>
        Combine(left, right, Expression.OrElse);

    /// <summary>
    /// Merges two lambdas into one sharing a single parameter (no Expression.Invoke, which EF Core cannot translate).
    /// </summary>
    private static Expression<Func<T, bool>> Combine<T>(
        Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right,
        Func<Expression, Expression, BinaryExpression> combine
    )
    {
        var parameter = left.Parameters[0];
        var rightBody = new ParameterReplacer(right.Parameters[0], parameter).Visit(right.Body);
        return Expression.Lambda<Func<T, bool>>(combine(left.Body, rightBody), parameter);
    }

    private sealed class ParameterReplacer(ParameterExpression from, Expression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == from ? to : base.VisitParameter(node);
    }
}
