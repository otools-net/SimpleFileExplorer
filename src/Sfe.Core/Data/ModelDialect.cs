using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// What the model writes differently on each provider: schema, collations, computed columns, quoted names.
/// SQL Server's default collation already ignores case; SQLite marks columns <c>NOCASE</c>; PostgreSQL uses the ICU
/// collations its first migrations create (<see cref="PostgresCollations"/>).
/// </summary>
internal sealed class ModelDialect
{
    private ModelDialect() { }

    public static ModelDialect SqlServer { get; } =
        new()
        {
            Schema = SfeDbContext.Schema,
            IsSqlServer = true,
            PixelsSql = "CAST([Width] AS bigint) * [Height]",
            BinaryCollation = "Latin1_General_BIN2",
        };

    public static ModelDialect Sqlite { get; } =
        new()
        {
            NoCase = "NOCASE",
            PathCollation = LibraryPaths.IsCaseInsensitiveFileSystem ? "NOCASE" : null,
            PixelsSql = "\"Width\" * \"Height\"",
        };

    /// <summary>
    /// Paths always under <c>sfe_path</c> (its definition, not its name, follows the file system: the model stays the
    /// same on every machine); stored computed columns, the only ones PostgreSQL indexes.
    /// </summary>
    public static ModelDialect Postgres { get; } =
        new()
        {
            Schema = PostgresCollations.Schema,
            IsPostgres = true,
            NoCase = PostgresCollations.NoCase,
            PathCollation = PostgresCollations.Path,
            KeyCollation = "C",
            BinaryCollation = "C",
            PixelsSql = "CAST(\"Width\" AS bigint) * \"Height\"",
            StoredComputedColumns = true,
        };

    public static ModelDialect Of(DatabaseFacade database) =>
        database.IsSqlServer() ? SqlServer
        : database.IsNpgsql() ? Postgres
        : Sqlite;

    public string? Schema { get; private init; }
    public bool IsSqlServer { get; private init; }
    public bool IsPostgres { get; private init; }

    /// <summary>Names, extensions, tags, accounts: one value whatever its case. Null: the default does it.</summary>
    public string? NoCase { get; private init; }

    /// <summary>The library's full paths, compared as the server's file system does. Null: the default.</summary>
    public string? PathCollation { get; private init; }

    /// <summary>Keys compared byte by byte, in ranges (a connection's normalised paths). Null: the default.</summary>
    public string? KeyCollation { get; private init; }

    /// <summary>Sort keys compared byte by byte (<c>NameKey</c>). Null: the default does it.</summary>
    public string? BinaryCollation { get; private init; }

    public string PixelsSql { get; private init; } = "";
    public bool StoredComputedColumns { get; private init; }

    /// <summary>A column's name in raw SQL (check constraints): quoted on PostgreSQL, which folds others.</summary>
    public string Column(string name) => IsPostgres ? $"\"{name}\"" : name;

    public void CaseInsensitive<T>(PropertyBuilder<T> property)
    {
        if (NoCase is not null)
            property.UseCollation(NoCase);
    }

    public void LibraryPath(PropertyBuilder<string> property)
    {
        if (PathCollation is not null)
            property.UseCollation(PathCollation);
    }

    public void Key(PropertyBuilder<string> property)
    {
        if (KeyCollation is not null)
            property.UseCollation(KeyCollation);
    }

    /// <summary><c>Pixels</c> = width × height, virtual where it can be (SQLite adds it to existing tables).</summary>
    public void Pixels(PropertyBuilder<long?> property) =>
        property.HasComputedColumnSql(PixelsSql, stored: StoredComputedColumns);
}
