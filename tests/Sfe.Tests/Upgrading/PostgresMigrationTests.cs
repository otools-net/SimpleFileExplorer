using Microsoft.EntityFrameworkCore;
using Npgsql;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Upgrading;

/// <summary>
/// The PostgreSQL migrations on a real server: inconclusive unless <c>SFE_TEST_POSTGRES</c> is a connection string to
/// one, without a database (agents/tools/postgres-check/tests.sh starts one in Docker). Each test makes a scratch
/// database and drops it. A data migration gets a test here, as in <see cref="SqlServerMigrationTests"/>.
/// </summary>
[TestClass]
[TestCategory("Postgres")]
public sealed class PostgresMigrationTests
{
    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    public async Task EveryMigrationOfBothContextsAppliesToOneEmptyDatabase()
    {
        await using var scratch = Scratch();
        await using var index = scratch.Index();
        await using var access = scratch.Access();

        // One database for both, as the first space's: the second finds the collations made.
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
    public async Task CollationsIgnoreCaseForNamesAndFollowTheFileSystemForPaths()
    {
        await using var scratch = Scratch();
        await using var index = scratch.Index();
        await index.Database.MigrateAsync(Token);

        Assert.IsTrue(await AskAsync(index, "SELECT 'Éte.JPG' = 'éte.jpg' COLLATE sfe_nocase"));
        Assert.IsFalse(await AskAsync(index, "SELECT 'ete.jpg' = 'éte.jpg' COLLATE sfe_nocase"), "accents count");
        Assert.AreEqual(
            LibraryPaths.IsCaseInsensitiveFileSystem,
            await AskAsync(index, "SELECT 'A/b' = 'a/B' COLLATE sfe_path")
        );
    }

    [TestMethod]
    public async Task DatesOfEveryKindAreKeptAsWritten()
    {
        await using var scratch = Scratch();
        await using var index = scratch.Index();
        await index.Database.MigrateAsync(Token);
        var written = new DateTime(2026, 11, 30, 12, 34, 56);

        foreach (var kind in new[] { DateTimeKind.Utc, DateTimeKind.Local, DateTimeKind.Unspecified })
        {
            index.TaskRuns.Add(
                new TaskRun
                {
                    Task = Core.Tasks.BackgroundTaskKind.Scan,
                    Trigger = Core.Tasks.TaskTrigger.Manual,
                    Started = DateTime.SpecifyKind(written, kind),
                }
            );
        }
        await index.SaveChangesAsync(Token);

        var read = await index.TaskRuns.AsNoTracking().Select(r => r.Started).ToListAsync(Token);
        Assert.HasCount(3, read);
        Assert.IsTrue(read.All(d => d == written), string.Join(", ", read));
        var later = DateTime.SpecifyKind(written.AddMinutes(1), DateTimeKind.Utc);
        Assert.AreEqual(3, await index.TaskRuns.CountAsync(r => r.Started < later, Token), "a Utc parameter");
    }

    // The SQL is the tests' own constant text, never a value from outside.
#pragma warning disable EF1003
    private static async Task<bool> AskAsync(DbContext db, string sql) =>
        await db.Database.SqlQueryRaw<bool>("SELECT (" + sql + ") AS \"Value\"").SingleAsync();
#pragma warning restore EF1003

    private static ScratchDatabase Scratch()
    {
        if (TestLibrary.PostgresServer is null)
            Assert.Inconclusive("No PostgreSQL: set SFE_TEST_POSTGRES to a connection string without a database.");
        return new ScratchDatabase(TestLibrary.PostgresServer!);
    }

    /// <summary>A database of its own on the server, dropped when disposed.</summary>
    private sealed class ScratchDatabase(string server) : IAsyncDisposable
    {
        private readonly string _connectionString = new NpgsqlConnectionStringBuilder(server)
        {
            Database = $"sfe_migration_test_{Guid.NewGuid():N}",
        }.ConnectionString;

        public SfeDbContext Index() =>
            new(
                Options<SfeDbContext>(builder =>
                    SfeDatabase.Configure(builder, DatabaseProvider.Postgres, _connectionString)
                )
            );

        public AccessDbContext Access() =>
            new(
                Options<AccessDbContext>(builder =>
                    SfeDatabase.Configure(
                        builder,
                        DatabaseProvider.Postgres,
                        _connectionString,
                        AccessDbContext.MigrationsHistoryTable
                    )
                )
            );

        public async ValueTask DisposeAsync()
        {
            NpgsqlConnection.ClearAllPools();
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
