using System.IO.Compression;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Backup;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Tests.Upgrading;

/// <summary>
/// The SQLite copies of <see cref="BackupWriter"/> (the routes' backups: <see cref="MigrationTests"/>).
/// </summary>
[TestClass]
public sealed class BackupWriterTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sfe-tests", $"backup-{Guid.NewGuid():N}");

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Initialize() => Directory.CreateDirectory(_folder);

    [TestCleanup]
    public void Cleanup()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task ADatabaseLockedForAMomentIsBackedUpOnceTheLockIsGone()
    {
        // The full suite's flake: another connection's lock failed the backup at once ("database is locked", a 500).
        var path = Path.Combine(_folder, "index.db");
        var connectionString = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        await using var holder = new SqliteConnection(connectionString);
        await holder.OpenAsync(TestContext.CancellationToken);
        await ExecuteAsync(holder, "CREATE TABLE Files (Name TEXT); INSERT INTO Files VALUES ('a.jpg')");
        // A rollback journal (a new database's): an exclusive lock keeps readers out, where WAL lets them read.
        await ExecuteAsync(holder, "BEGIN EXCLUSIVE; INSERT INTO Files VALUES ('b.jpg')");

        var writer = new ServiceCollection()
            .AddOptions()
            .AddLogging()
            .AddSingleton<BackupWriter>()
            .BuildServiceProvider()
            .GetRequiredService<BackupWriter>();
        // The copy blocks its thread while it waits.
        var backup = Task.Run(() =>
            writer.WriteAsync(
                new BackupContents(
                    "2.0.0",
                    "2.0.0",
                    [new BackupDatabase("databases/index.db", "The index", DatabaseProvider.Sqlite, connectionString)],
                    [],
                    []
                ),
                TestContext.CancellationToken
            )
        );
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.CancellationToken);
        Assert.IsFalse(backup.IsCompleted, "the backup waits for the lock");
        await ExecuteAsync(holder, "COMMIT");
        var archive = await backup;

        try
        {
            Assert.AreEqual(2L, await CountFilesAsync(archive.Path));
        }
        finally
        {
            File.Delete(archive.Path);
        }
    }

    private async Task<long> CountFilesAsync(string zipPath)
    {
        var copy = Path.Combine(_folder, "restored.db");
        using (var zip = ZipFile.OpenRead(zipPath))
            zip.GetEntry("databases/index.db")!.ExtractToFile(copy);
        await using var restored = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = copy, Pooling = false }.ToString()
        );
        await restored.OpenAsync(TestContext.CancellationToken);
        await using var command = restored.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Files";
        return (long)(await command.ExecuteScalarAsync(TestContext.CancellationToken))!;
    }

    private async Task ExecuteAsync(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(TestContext.CancellationToken);
    }
}
