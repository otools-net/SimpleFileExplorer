using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// SFE's <c>EF.Functions.Like</c> ignores case, as SQL Server's and SQLite's do. On PostgreSQL <c>LIKE</c> follows
/// case, and is refused on the nondeterministic collations (<see cref="PostgresCollations"/>) before 18: each is
/// rewritten to <c>ILIKE</c> under the deterministic ICU collation (Unicode case folding whatever the database's
/// locale), before the query is compiled. No index helps a <c>%term%</c>, as on the others.
/// </summary>
internal sealed class PostgresLike : IQueryExpressionInterceptor
{
    public static readonly PostgresLike Instance = new();

    private static readonly MethodInfo Collate = typeof(RelationalDbFunctionsExtensions)
        .GetMethod(nameof(RelationalDbFunctionsExtensions.Collate))!
        .MakeGenericMethod(typeof(string));

    private static readonly MethodInfo ILike = Like(typeof(NpgsqlDbFunctionsExtensions), "ILike", 3);
    private static readonly MethodInfo ILikeEscaped = Like(typeof(NpgsqlDbFunctionsExtensions), "ILike", 4);

    private PostgresLike() { }

    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData) =>
        new Rewriter().Visit(queryExpression);

    private static MethodInfo Like(Type type, string name, int parameters) =>
        type.GetMethods()
            .Single(m =>
                m.Name == name
                && m.GetParameters() is { } p
                && p.Length == parameters
                && p.Skip(1).All(x => x.ParameterType == typeof(string))
            );

    private sealed class Rewriter : ExpressionVisitor
    {
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            var visited = (MethodCallExpression)base.VisitMethodCall(node);
            if (
                visited.Method.DeclaringType != typeof(DbFunctionsExtensions)
                || visited.Method.Name != nameof(DbFunctionsExtensions.Like)
            )
            {
                return visited;
            }

            var arguments = visited.Arguments;
            var functions = arguments[0];
            var collated = Expression.Call(
                Collate,
                functions,
                arguments[1],
                Expression.Constant(PostgresCollations.Search)
            );
            return arguments.Count == 3
                ? Expression.Call(ILike, functions, collated, arguments[2])
                : Expression.Call(ILikeEscaped, functions, collated, arguments[2], arguments[3]);
        }
    }
}
