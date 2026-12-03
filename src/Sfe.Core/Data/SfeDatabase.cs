using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>The EF Core options of a database, by provider: SQL Server, SQLite or PostgreSQL.</summary>
public static class SfeDatabase
{
    /// <summary>PostgreSQL's migrations live in a project of their own (EF picks migrations by context type).</summary>
    public const string PostgresMigrationsAssembly = "Sfe.Core.Postgres";

    /// <remarks>
    /// The search counts its matches up to a cap with an unordered <c>Take(n).Count()</c>: any n rows give the same
    /// count, and an ordering would cost a sort of every match (even <c>ORDER BY (SELECT 1)</c> on SQLite). EF can't
    /// silence a warning for one query, so the row limiting one is off; pages must still be ordered.
    /// </remarks>
    /// <param name="builder">The options being built.</param>
    /// <param name="provider">The database's provider.</param>
    /// <param name="connectionString">Where the database is.</param>
    /// <param name="migrationsHistoryTable">
    /// The access tables (<see cref="AccessDbContext"/>) share the first library's database and keep their own history.
    /// </param>
    public static DbContextOptionsBuilder Configure(
        DbContextOptionsBuilder builder,
        DatabaseProvider provider,
        string connectionString,
        string migrationsHistoryTable = "__EFMigrationsHistory"
    ) =>
        (
            provider switch
            {
                DatabaseProvider.SqlServer => builder.UseSqlServer(connectionString, sql =>
                {
                    sql.MigrationsHistoryTable(migrationsHistoryTable, SfeDbContext.Schema);
                    sql.EnableRetryOnFailure();
                }),
                DatabaseProvider.Sqlite => builder.UseSqlite(connectionString).AddInterceptors(SqliteOpenGate.Instance),
                DatabaseProvider.Postgres => builder
                    .UseNpgsql(PreparePostgres(connectionString), npgsql =>
                    {
                        npgsql.MigrationsHistoryTable(migrationsHistoryTable, PostgresCollations.Schema);
                        npgsql.MigrationsAssembly(PostgresMigrationsAssembly);
                        npgsql.EnableRetryOnFailure();
                    })
                    .AddInterceptors(PostgresLike.Instance),
                _ => throw new NotSupportedException($"Database provider '{provider}' is not supported."),
            }
        ).ConfigureWarnings(w => w.Ignore(CoreEventId.RowLimitingOperationWithoutOrderByWarning));

    /// <summary>
    /// Starts the search path with SFE's schema when the connection string sets none: the collations (made in it) are
    /// named without a schema.
    /// </summary>
    public static string PreparePostgres(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(builder.SearchPath))
            return connectionString;
        builder.SearchPath = PostgresCollations.Schema;
        return builder.ToString();
    }

    /// <summary>
    /// Makes a relative SQLite <c>Data Source</c> relative to <paramref name="basePath"/> instead of the current
    /// directory, and creates its folder (SQLite creates the file, not the folders above it).
    /// </summary>
    public static string PrepareSqlite(string connectionString, string? basePath)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        var dataSource = builder.DataSource;
        if (
            string.IsNullOrWhiteSpace(dataSource)
            || dataSource == ":memory:"
            || builder.Mode == SqliteOpenMode.Memory
            || dataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
        )
        {
            return connectionString;
        }

        var fullPath = Path.GetFullPath(dataSource, basePath ?? Directory.GetCurrentDirectory());
        if (Path.GetDirectoryName(fullPath) is { Length: > 0 } directory)
            Directory.CreateDirectory(directory);

        builder.DataSource = fullPath;
        return builder.ToString();
    }
}
