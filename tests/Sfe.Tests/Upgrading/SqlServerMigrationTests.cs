using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Tests.Upgrading;

/// <summary>
/// The SQL Server migrations on a real server (the rest of the suite runs on SQLite): inconclusive unless
/// <c>SFE_TEST_SQLSERVER</c> is a connection string to one, without a database (LocalDB:
/// <c>Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true</c>). Each test makes a
/// scratch database and drops it. A data migration gets a test here: migrate to the one before, seed rows in SQL (the
/// model of that time, not today's), migrate on, read them back.
/// </summary>
[TestClass]
[TestCategory("SqlServer")]
public sealed class SqlServerMigrationTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("SFE_TEST_SQLSERVER");

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    public async Task EveryMigrationOfBothContextsAppliesToAnEmptyDatabase()
    {
        await using var scratch = Scratch();
        await using var index = scratch.Index();
        await using var access = scratch.Access();

        await index.Database.MigrateAsync(Token);
        await access.Database.MigrateAsync(Token);

        CollectionAssert.AreEqual(
            index.Database.GetMigrations().ToList(),
            (await index.Database.GetAppliedMigrationsAsync(Token)).ToList()
        );
        CollectionAssert.AreEqual(
            access.Database.GetMigrations().ToList(),
            (await access.Database.GetAppliedMigrationsAsync(Token)).ToList()
        );
        Assert.IsFalse(index.Database.HasPendingModelChanges(), "index: a model change without its migration");
        Assert.IsFalse(access.Database.HasPendingModelChanges(), "access: a model change without its migration");
    }

    [TestMethod]
    public async Task FingerprintsV2ClearsVersion1FingerprintsAndKeepsVersion2()
    {
        await using var scratch = Scratch();
        await using var index = scratch.Index();
        var migrator = index.GetService<IMigrator>();
        await migrator.MigrateAsync(Before(index, "FingerprintsV2"), cancellationToken: Token);
        var version1 = new string('a', 40);
        var version2 = "2:" + new string('b', 32);
        await index.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO [SFE].[Directories] ([Name], [FullName], [CreationTime], [LastAccessTime], [LastWriteTime],
                [RegisterTime])
            VALUES (N'', N'', SYSDATETIME(), SYSDATETIME(), SYSDATETIME(), SYSDATETIME());
            INSERT INTO [SFE].[Files] ([DirectoryId], [Name], [FullName], [Extension], [Size], [Sha1], [CreationTime],
                [LastAccessTime], [LastWriteTime], [RegisterTime])
            SELECT SCOPE_IDENTITY(), [Name], [Name], N'.jpg', 1, [Sha1], SYSDATETIME(), SYSDATETIME(), SYSDATETIME(),
                SYSDATETIME()
            FROM (VALUES (N'old.jpg', {0}), (N'new.jpg', {1}), (N'none.jpg', NULL)) AS seed ([Name], [Sha1]);
            """,
            [version1, version2],
            Token
        );

        await migrator.MigrateAsync(cancellationToken: Token);

        var fingerprints = await index
            .Database.SqlQueryRaw<Fingerprint>("SELECT [Name], [Sha1] FROM [SFE].[Files]")
            .ToDictionaryAsync(file => file.Name, file => file.Sha1, Token);
        Assert.IsNull(fingerprints["old.jpg"], "a version 1 fingerprint is cleared");
        Assert.AreEqual(version2, fingerprints["new.jpg"]);
        Assert.IsNull(fingerprints["none.jpg"]);
    }

    private static string Before(DbContext context, string migration)
    {
        var all = context.Database.GetMigrations().ToList();
        var at = all.FindIndex(id => id.EndsWith("_" + migration, StringComparison.Ordinal));
        Assert.IsGreaterThan(0, at, $"no migration {migration} with one before it");
        return all[at - 1];
    }

    private static ScratchDatabase Scratch()
    {
        if (string.IsNullOrWhiteSpace(Server))
            Assert.Inconclusive("No SQL Server: set SFE_TEST_SQLSERVER to a connection string without a database.");
        return new ScratchDatabase(Server);
    }

    private sealed record Fingerprint(string Name, string? Sha1);

    /// <summary>A database of its own on the server, dropped when disposed.</summary>
    private sealed class ScratchDatabase(string server) : IAsyncDisposable
    {
        private readonly string _connectionString = new SqlConnectionStringBuilder(server)
        {
            InitialCatalog = $"SfeMigrationTest_{Guid.NewGuid():N}",
        }.ConnectionString;

        public SfeDbContext Index() =>
            new(
                Options<SfeDbContext>(builder =>
                    SfeDatabase.Configure(builder, DatabaseProvider.SqlServer, _connectionString)
                )
            );

        public AccessDbContext Access() =>
            new(
                Options<AccessDbContext>(builder =>
                    SfeDatabase.Configure(
                        builder,
                        DatabaseProvider.SqlServer,
                        _connectionString,
                        AccessDbContext.MigrationsHistoryTable
                    )
                )
            );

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
}
