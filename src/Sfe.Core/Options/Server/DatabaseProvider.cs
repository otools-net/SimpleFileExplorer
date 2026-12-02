namespace Otools.Net.Sfe.Core.Options.Server;

/// <summary>The kinds of database SFE works with (<see cref="DatabaseOptions.Provider"/>).</summary>
public enum DatabaseProvider
{
    /// <summary>Microsoft SQL Server (LocalDB included).</summary>
    SqlServer,

    /// <summary>SQLite: one file, nothing to install.</summary>
    Sqlite,

    /// <summary>PostgreSQL 15 or later (agents/docs/development/postgres.md).</summary>
    Postgres,
}
