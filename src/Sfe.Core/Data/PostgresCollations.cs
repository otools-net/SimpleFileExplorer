using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The schema and ICU collations SFE makes on PostgreSQL (agents/docs/development/postgres.md). Made by raw SQL at the
/// top of each context's first migration, not <c>HasCollation</c>: both contexts may share a database, and
/// <see cref="Path"/>'s definition follows the file system of the server that creates it.
/// </summary>
internal static class PostgresCollations
{
    /// <summary>Lowercase: the connection's search path finds the collations in it by their bare names.</summary>
    public const string Schema = "sfe";

    /// <summary>Case-insensitive, accent-sensitive (SQL Server's <c>CI_AS</c>): names, tags, accounts.</summary>
    public const string NoCase = "sfe_nocase";

    /// <summary>The library's full paths: <see cref="NoCase"/>'s rule where the file system ignores case.</summary>
    public const string Path = "sfe_path";

    /// <summary>Deterministic ICU (Unicode case folding in <c>ILIKE</c>, whatever the database's locale).</summary>
    public const string Search = "und-x-icu";

    private const string NoCaseDefinition = "provider = icu, locale = 'und-u-ks-level2', deterministic = false";
    private const string CaseDefinition = "provider = icu, locale = 'und', deterministic = true";

    /// <summary>The SQL making the schema and both collations, when missing.</summary>
    public static string CreateSql() =>
        $"""
            CREATE SCHEMA IF NOT EXISTS {Schema};
            CREATE COLLATION IF NOT EXISTS {Schema}.{NoCase} ({NoCaseDefinition});
            CREATE COLLATION IF NOT EXISTS {Schema}.{Path} ({PathDefinition});
            """;

    private static string PathDefinition =>
        LibraryPaths.IsCaseInsensitiveFileSystem ? NoCaseDefinition : CaseDefinition;
}
