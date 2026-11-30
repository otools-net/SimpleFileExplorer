namespace Otools.Net.Sfe.Core.Options;

public enum DatabaseProvider
{
    SqlServer,
    Sqlite,

    /// <summary>PostgreSQL 15 or later (agents/docs/development/postgres.md).</summary>
    Postgres,
}
