using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// Temporary folder tree with odd and Unicode names, plus a few media files, and a SQLite index file next to it; or,
/// when <c>SFE_TEST_POSTGRES</c> names a PostgreSQL server (a connection string without a database), a database of its
/// own there, dropped with the library (agents/tools/postgres-check/tests.sh).
/// </summary>
public sealed class TestLibrary : IDisposable
{
    public const string SpecialFolder = "S̷͎̿͐ĕ̴̗͊ͅṗ̵̗͓̋ĉ̵̺̚i̸͉̿̓ȧ̴̙l̴̙̊ ̸̜̺͑F̶̠̓̅o̵̗̊͝l̴̡̗͊d̷͍̱͋e̷̙̼͂r̴̘̈́̄";

    /// <summary>The setup code of the HTTP tests' servers (<c>Sfe:Setup:Code</c>).</summary>
    public const string SetupCode = "test-setup-code-0123";

    /// <summary>The PostgreSQL server the suite runs on, or null for SQLite.</summary>
    public static readonly string? PostgresServer = Environment.GetEnvironmentVariable("SFE_TEST_POSTGRES")
        is { Length: > 0 } server
        ? server
        : null;

    private const int Kb = 1024;
    private const int Mb = 1024 * Kb;

    public TestLibrary()
    {
        BasePath = Path.Combine(Path.GetTempPath(), "sfe-tests", Guid.NewGuid().ToString("N"));
        Root = Path.Combine(BasePath, "Root");
        DatabasePath = Path.Combine(BasePath, "index.db");
        PostgresDatabase = $"sfe_test_{Path.GetFileName(BasePath)}";
        ThumbnailPath = Path.Combine(BasePath, "thumbs");

        AddFile("RFile1.txt", 10);
        AddFile("RFile2", 2 * Kb);
        AddFile("100%_done[1].txt", 10);
        AddFile("ChildDir/AFile1.txt", 10);
        AddFile("ChildDir/AFile2", 10);
        AddFile("RepeatedDir/RDFile1.txt", 10);
        AddFile("RepeatedDir/RDFile2.txt", 10);
        AddFile("RepeatedDir/ChildDir/AFile1.txt", 10);
        AddFile("RepeatedDir/ChildDir/AFile2", 10);
        AddFile("RepeatedDir/RepeatedDir/RDFile1.txt", 10);
        AddFile("RepeatedDir/RepeatedDir/RDFile2.txt", 10);
        AddFile("SpecialDir/SDEnglish.con", 10);
        AddFile("SpecialDir/SDEspañol", 10);
        AddFile("SpecialDir/SDРусский.txt", 10);
        AddFile($"SpecialDir/{SpecialFolder}/SFEnglish.con", 10);
        AddFile($"SpecialDir/{SpecialFolder}/SFEspañol", 10);
        AddFile($"SpecialDir/{SpecialFolder}/SFРусский.txt", 10);
        AddFile("Media/Holiday 2020.mp4", 5 * Mb);
        AddFile("Media/Episode 10.mkv", 300 * Kb);
        AddFile("Media/Episode 2.mkv", 200 * Kb);
        AddFile("Media/photo.jpg", 3 * Kb);
    }

    public string BasePath { get; }
    public string Root { get; }
    public string DatabasePath { get; }
    public string ThumbnailPath { get; }
    public string SettingsPath => Path.Combine(BasePath, "settings.json");
    public string LogsPath => Path.Combine(BasePath, "logs");
    public string ConnectionString =>
        PostgresServer is null
            ? $"Data Source={DatabasePath}"
            : new NpgsqlConnectionStringBuilder(PostgresServer) { Database = PostgresDatabase }.ConnectionString;

    public static bool IsPostgres => PostgresServer is not null;

    /// <summary>The provider tests run on: SQLite, or PostgreSQL with <c>SFE_TEST_POSTGRES</c>.</summary>
    public static string Provider => IsPostgres ? "Postgres" : "Sqlite";

    /// <summary>This library's database on PostgreSQL (its spaces' are named from it: <c>…_&lt;slug&gt;</c>).</summary>
    public string PostgresDatabase { get; }

    /// <summary>
    /// A <c>LIKE</c> pattern for the values starting with <paramref name="value"/>: what a test's query uses instead of
    /// <c>StartsWith</c>, which EF sends as a <c>LIKE</c> PostgreSQL refuses on its case-insensitive columns before 18
    /// (SFE rewrites <c>EF.Functions.Like</c>, not <c>StartsWith</c>).
    /// </summary>
    public static string LikePrefix(string value) => SearchPredicateBuilder.EscapeLike(value) + "%";

    /// <summary>For a test of SQLite itself (its file, its pool): inconclusive on PostgreSQL.</summary>
    public static void RequireSqlite()
    {
        if (IsPostgres)
            Assert.Inconclusive("SQLite only: the suite runs on PostgreSQL (SFE_TEST_POSTGRES).");
    }

    /// <summary>Folders under (and including) <see cref="Root"/>.</summary>
    public int DirectoryCount => Directory.GetDirectories(Root, "*", SearchOption.AllDirectories).Length + 1;

    public string FullPath(string relative) => Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));

    public string AddFile(string relative, long size)
    {
        var path = FullPath(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var stream = File.Create(path))
        {
            // Some real content so fingerprints differ, then grow to the requested size.
            var header = System.Text.Encoding.UTF8.GetBytes(relative.PadRight(128, '.'));
            stream.Write(header, 0, (int)Math.Min(header.Length, size));
            stream.SetLength(size);
        }

        return path;
    }

    public Dictionary<string, string?> Settings() =>
        new()
        {
            ["ConnectionStrings:Sfe"] = ConnectionString,
            ["Sfe:Root"] = Root,
            ["Sfe:DataServer"] = "",
            ["Sfe:Database:Provider"] = Provider,
            ["Sfe:Thumbnails:CacheDirectory"] = ThumbnailPath,
            ["Sfe:SettingsFile"] = SettingsPath,
            ["Sfe:Setup:Code"] = SetupCode,
            // The test clients aren't on the server's own computer (no remote address): a Local server would refuse
            // them. Tests of the Local mode remove it, or set Local.
            ["Sfe:Mode"] = "External",
            // Never next to the app (src/Sfe.Api/data): a test without a code makes one, the installation page writes.
            ["Sfe:Setup:CodeFile"] = Path.Combine(BasePath, "setup-code.txt"),
            ["Sfe:InstallationFile"] = Path.Combine(BasePath, "installation.json"),
            ["Sfe:Security:KeysDirectory"] = Path.Combine(BasePath, "keys"),
            // The daily log files, when a test turns them on (Sfe:Logs:WriteFiles).
            ["Sfe:Logs:Directory"] = LogsPath,
            // Scan as you go would index the folders tests list behind their backs: the tests of it turn it on.
            ["Sfe:Scan:IndexWhenListed"] = "false",
        };

    public void Dispose()
    {
        if (IsPostgres)
        {
            DropPostgresDatabases();
        }
        else
        {
            // Only this library's pool: ClearAllPools would dispose handles that parallel tests are opening.
            // The app may normalise the connection string, so clear both forms.
            SqliteConnection.ClearPool(new SqliteConnection(ConnectionString));
            SqliteConnection.ClearPool(new SqliteConnection(SfeDatabase.PrepareSqlite(ConnectionString, null)));
        }
        try
        {
            Directory.Delete(BasePath, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: the OS temp cleanup will get it.
        }
    }

    /// <summary>
    /// The index of the space <paramref name="slug"/> exists: its SQLite file, or its PostgreSQL database.
    /// </summary>
    public bool HasSpaceDatabase(string slug)
    {
        if (!IsPostgres)
            return File.Exists(Path.Combine(BasePath, "tenants", slug + ".db"));
        using var connection = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(PostgresServer) { Database = "postgres", Pooling = false }.ToString()
        );
        connection.Open();
        using var find = new NpgsqlCommand("SELECT COUNT(*) FROM pg_database WHERE datname = @name", connection);
        find.Parameters.AddWithValue("name", $"{PostgresDatabase}_{slug}");
        return (long)find.ExecuteScalar()! > 0;
    }

    /// <summary>A context on this library's accounts database, whichever the provider.</summary>
    public AccessDbContext AccessContext()
    {
        var options = new DbContextOptionsBuilder<AccessDbContext>();
        SfeDatabase.Configure(
            options,
            IsPostgres ? DatabaseProvider.Postgres : DatabaseProvider.Sqlite,
            ConnectionString,
            AccessDbContext.MigrationsHistoryTable
        );
        return new AccessDbContext(options.Options);
    }

    /// <summary>This library's database and its spaces', whatever still holds a connection to them.</summary>
    private void DropPostgresDatabases()
    {
        NpgsqlConnection.ClearPool(new NpgsqlConnection(ConnectionString));
        NpgsqlConnection.ClearPool(new NpgsqlConnection(SfeDatabase.PreparePostgres(ConnectionString)));
        try
        {
            using var connection = new NpgsqlConnection(
                new NpgsqlConnectionStringBuilder(PostgresServer) { Database = "postgres", Pooling = false }.ToString()
            );
            connection.Open();
            var names = new List<string>();
            using (var find = new NpgsqlCommand("SELECT datname FROM pg_database WHERE datname LIKE @name", connection))
            {
                find.Parameters.AddWithValue("name", PostgresDatabase + "%");
                using var reader = find.ExecuteReader();
                while (reader.Read())
                    names.Add(reader.GetString(0));
            }
            foreach (var name in names)
            {
                using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", connection);
                drop.ExecuteNonQuery();
            }
        }
        catch (NpgsqlException)
        {
            // Best effort: agents/tools/postgres-check/tests.sh removes the whole server after the run.
        }
    }
}
