using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// A database of its own on the SQL Server that <c>SFE_TEST_SQLSERVER</c> names (a connection string without a
/// database; LocalDB: <c>Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true</c>),
/// dropped when disposed. The rest of the suite runs on SQLite or PostgreSQL.
/// </summary>
internal sealed class SqlServerScratch : IAsyncDisposable
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("SFE_TEST_SQLSERVER");

    private readonly string _connectionString;

    private SqlServerScratch(string server) =>
        _connectionString = new SqlConnectionStringBuilder(server)
        {
            InitialCatalog = $"SfeMigrationTest_{Guid.NewGuid():N}",
        }.ConnectionString;

    /// <summary>A scratch database; the test is inconclusive without <c>SFE_TEST_SQLSERVER</c>.</summary>
    public static SqlServerScratch Create()
    {
        if (string.IsNullOrWhiteSpace(Server))
            Assert.Inconclusive("No SQL Server: set SFE_TEST_SQLSERVER to a connection string without a database.");
        return new SqlServerScratch(Server);
    }

    /// <summary>A context of the index database.</summary>
    public SfeDbContext Index() =>
        new(
            Options<SfeDbContext>(builder =>
                SfeDatabase.Configure(builder, DatabaseProvider.SqlServer, _connectionString)
            )
        );

    /// <summary>The options of a context of the accounts' database.</summary>
    public DbContextOptions<AccessDbContext> AccessOptions() =>
        Options<AccessDbContext>(builder =>
            SfeDatabase.Configure(
                builder,
                DatabaseProvider.SqlServer,
                _connectionString,
                AccessDbContext.MigrationsHistoryTable
            )
        );

    /// <summary>A context of the accounts' database.</summary>
    public AccessDbContext Access() => new(AccessOptions());

    public async ValueTask DisposeAsync()
    {
        await using var index = Index();
        await index.Database.EnsureDeletedAsync();
    }

    private static DbContextOptions<T> Options<T>(Action<DbContextOptionsBuilder> configure)
        where T : DbContext
    {
        var builder = new DbContextOptionsBuilder<T>();
        configure(builder);
        return builder.Options;
    }
}
