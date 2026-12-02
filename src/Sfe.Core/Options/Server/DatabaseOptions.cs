namespace Otools.Net.Sfe.Core.Options.Server;

/// <summary>The database of the libraries and accounts.</summary>
public sealed class DatabaseOptions
{
    /// <summary>Which database server holds it: SQL Server, SQLite or PostgreSQL.</summary>
    public DatabaseProvider Provider { get; set; } = DatabaseProvider.SqlServer;

    /// <summary>Apply migrations (SQL Server) or create the schema (SQLite) on startup.</summary>
    public bool MigrateOnStartup { get; set; } = true;
}
