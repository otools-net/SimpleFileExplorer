using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Backup;

/// <summary>
/// A zip file with the databases (accounts, spaces and every library's index) and the configuration files, plus a
/// manifest saying where each came from. SQLite databases are copied with SQLite's online backup, consistent while
/// the app keeps working; SQL Server writes its own backup (<c>BACKUP DATABASE … COPY_ONLY</c>), added when this
/// computer can read it; PostgreSQL's are named, to be saved with <c>pg_dump</c>. Nothing is changed in the install.
/// </summary>
public sealed class BackupWriter(IOptionsMonitor<BackupOptions> options, ILogger<BackupWriter> logger)
{
    /// <summary>The manifest's name in the zip file.</summary>
    public const string ManifestEntry = "manifest.json";

    /// <summary>The readme's name in the zip file.</summary>
    public const string ReadmeEntry = "README.txt";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>Writes the backup of <paramref name="contents"/> into a new zip file in the temporary folder.</summary>
    public async Task<BackupArchive> WriteAsync(BackupContents contents, CancellationToken cancellationToken = default)
    {
        var created = DateTime.Now;
        var version = contents.Version ?? "before-1.37.0";
        var fileName = $"SFE-backup-{version}-{created:yyyyMMdd-HHmmss}.zip";
        var path = Path.Combine(Path.GetTempPath(), $"sfe-backup-{Guid.NewGuid():N}.zip");

        try
        {
            await WriteZipAsync(path, new BackupRun(contents, created, contents.Notes.ToList()), cancellationToken);
            logger.LogInformation(
                "Backup written: {Databases} databases, {Files} configuration files",
                contents.Databases.Count,
                contents.Files.Count(f => File.Exists(f.Path))
            );
            return new BackupArchive(path, fileName, new FileInfo(path).Length);
        }
        catch
        {
            TryDelete(path);
            throw;
        }
    }

    /// <summary>One backup being written: what goes in it, when it was made, the notes its steps add.</summary>
    private sealed record BackupRun(BackupContents Contents, DateTime Created, List<string> Notes);

    /// <summary>The zip at <paramref name="path"/>: the databases, the files, the manifest and the README.</summary>
    private async Task WriteZipAsync(string path, BackupRun run, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            1 << 16,
            FileOptions.Asynchronous
        );
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        var databases = await AddDatabasesAsync(zip, run, cancellationToken);
        var files = AddFiles(zip, run.Contents.Files);
        var (contents, created, notes) = run;
        var manifest = new
        {
            application = "SFE",
            version = contents.Version,
            madeBy = contents.MadeBy,
            created = created.ToUniversalTime(),
            machine = Environment.MachineName,
            databases,
            files,
            notes,
        };
        await WriteEntryAsync(zip, ManifestEntry, JsonSerializer.Serialize(manifest, Json), cancellationToken);
        await WriteEntryAsync(
            zip,
            ReadmeEntry,
            Readme(contents.Version ?? "(before 1.37.0)", created, notes),
            cancellationToken
        );
    }

    /// <summary>Each database as its provider allows: in the zip, or named in it to be saved apart.</summary>
    private async Task<List<object>> AddDatabasesAsync(
        ZipArchive zip,
        BackupRun run,
        CancellationToken cancellationToken
    )
    {
        var databases = new List<object>();
        foreach (var database in run.Contents.Databases)
        {
            cancellationToken.ThrowIfCancellationRequested();
            databases.Add(
                database.Provider switch
                {
                    DatabaseProvider.Sqlite => AddSqlite(zip, database, run.Notes),
                    DatabaseProvider.Postgres => AddPostgres(database, run.Notes),
                    _ => await AddSqlServerAsync(zip, database, run.Created, run.Notes, cancellationToken),
                }
            );
        }

        return databases;
    }

    /// <summary>The files that exist, each under its entry name.</summary>
    private static List<object> AddFiles(ZipArchive zip, IReadOnlyList<BackupFile> files)
    {
        var added = new List<object>();
        foreach (var file in files)
        {
            if (!File.Exists(file.Path))
                continue;
            zip.CreateEntryFromFile(file.Path, file.Entry, CompressionLevel.Optimal);
            added.Add(new { entry = file.Entry, original = file.Path });
        }

        return added;
    }

    /// <summary>The online backup API copies a consistent state (the WAL included) while scans keep writing.</summary>
    private object AddSqlite(ZipArchive zip, BackupDatabase database, List<string> notes)
    {
        var source = new SqliteConnectionStringBuilder(database.ConnectionString)
        {
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        };
        if (!File.Exists(source.DataSource))
        {
            notes.Add($"{database.Description}: no database at {source.DataSource} (never used yet).");
            return new
            {
                entry = (string?)null,
                description = database.Description,
                provider = "sqlite",
                original = source.DataSource,
            };
        }

        var copy = Path.Combine(Path.GetTempPath(), $"sfe-backup-{Guid.NewGuid():N}.db");
        try
        {
            using (var from = new SqliteConnection(source.ToString()))
            using (
                var to = new SqliteConnection(
                    new SqliteConnectionStringBuilder { DataSource = copy, Pooling = false }.ToString()
                )
            )
            {
                from.Open();
                to.Open();
                SqliteCopy.Run(from, to);
            }

            zip.CreateEntryFromFile(copy, database.Entry, CompressionLevel.Fastest);
            return new
            {
                entry = database.Entry,
                description = database.Description,
                provider = "sqlite",
                original = source.DataSource,
            };
        }
        finally
        {
            TryDelete(copy);
        }
    }

    /// <summary>
    /// SQL Server writes the backup on its own computer: into <see cref="BackupOptions.SqlServerFolder"/> or its
    /// default backup folder. Added to the zip (and removed) when that path is readable from here, else left there.
    /// </summary>
    private async Task<object> AddSqlServerAsync(
        ZipArchive zip,
        BackupDatabase database,
        DateTime created,
        List<string> notes,
        CancellationToken cancellationToken
    )
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var name = connection.Database;
        var folder = await BackupFolderAsync(connection, cancellationToken);
        // The path is the database server's: its separator, whatever this computer uses.
        var separator = folder.Contains('\\') || !folder.Contains('/') ? '\\' : '/';
        var file = folder.TrimEnd('\\', '/') + separator + $"SFE-{name}-{created:yyyyMMdd-HHmmss}.bak";
        await BackupOnServerAsync(connection, file, cancellationToken);

        var entry = database.Entry + ".bak";
        if (File.Exists(file))
        {
            zip.CreateEntryFromFile(file, entry, CompressionLevel.Fastest);
            TryDelete(file);
            return new
            {
                entry,
                description = database.Description,
                provider = "sqlServer",
                database = name,
            };
        }

        notes.Add(
            $"{database.Description}: SQL Server wrote the backup of {name} to {file} on the database server, "
                + $"which this computer cannot read; it is not in this zip."
        );
        return new
        {
            entry = (string?)null,
            description = database.Description,
            provider = "sqlServer",
            database = name,
            serverFile = file,
        };
    }

    /// <summary>Where SQL Server writes the backup: the folder set, else its own default one.</summary>
    private async Task<string> BackupFolderAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        var folder = options.CurrentValue.SqlServerFolder;
        if (string.IsNullOrWhiteSpace(folder))
        {
            await using var ask = new SqlCommand(
                "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(4000))",
                connection
            );
            folder = await ask.ExecuteScalarAsync(cancellationToken) as string;
        }
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new InvalidOperationException(
                $"SQL Server has no default backup folder for {connection.Database}: set Sfe:Backup:SqlServerFolder."
            );
        }

        return folder;
    }

    /// <summary>A copy-only backup of the connection's database into <paramref name="file"/>, on its server.</summary>
    private static async Task BackupOnServerAsync(
        SqlConnection connection,
        string file,
        CancellationToken cancellationToken
    )
    {
        await using var backup = new SqlCommand(
            "BACKUP DATABASE @database TO DISK = @file WITH COPY_ONLY, INIT",
            connection
        )
        {
            CommandTimeout = 0,
        };
        backup.Parameters.AddWithValue("@database", connection.Database);
        backup.Parameters.AddWithValue("@file", file);
        await backup.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// PostgreSQL has no backup a client can ask the server to write: its data stays out of the zip, named in it, to
    /// be saved with <c>pg_dump</c> (docs/backups.md).
    /// </summary>
    private static object AddPostgres(BackupDatabase database, List<string> notes)
    {
        var name = new Npgsql.NpgsqlConnectionStringBuilder(database.ConnectionString).Database ?? "";
        notes.Add(
            $"{database.Description}: the PostgreSQL database {name} is not in this zip; "
                + "back it up with pg_dump (see Backups in the help)."
        );
        return new
        {
            entry = (string?)null,
            description = database.Description,
            provider = "postgres",
            database = name,
        };
    }

    private static async Task WriteEntryAsync(
        ZipArchive zip,
        string name,
        string text,
        CancellationToken cancellationToken
    )
    {
        await using var writer = new StreamWriter(
            zip.CreateEntry(name, CompressionLevel.Optimal).Open(),
            new UTF8Encoding(false)
        );
        await writer.WriteAsync(text.AsMemory(), cancellationToken);
    }

    private static string Readme(string version, DateTime created, IReadOnlyList<string> notes)
    {
        var text = new StringBuilder()
            .AppendLine($"Backup of SFE {version}, made {created:yyyy-MM-dd HH:mm:ss}.")
            .AppendLine()
            .AppendLine(
                "databases/  the databases: accounts, spaces, settings of spaces and users, and the index (tags...) "
                    + "of each library."
            )
            .AppendLine(
                "config/     the configuration files and the settings saved from the web pages (settings.json)."
            )
            .AppendLine("manifest.json says where each file came from.")
            .AppendLine()
            .AppendLine(
                "To restore: stop SFE, put each file back where manifest.json says (SQLite: "
                    + "replace the .db file and delete"
            )
            .AppendLine(
                "the -wal and -shm files next to it; SQL Server: RESTORE DATABASE from the .bak file; "
                    + "PostgreSQL: pg_restore of your pg_dump), then start the SFE"
            )
            .AppendLine(
                $"version {version}. The thumbnail and trickplay caches are not included: "
                    + $"they are made again when needed."
            )
            .AppendLine("This file holds password hashes and connection strings: keep it somewhere safe.");
        if (notes.Count > 0)
        {
            text.AppendLine().AppendLine("Notes:");
            foreach (var note in notes)
                text.AppendLine("- " + note);
        }

        return text.ToString();
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete {File}", path);
        }
    }
}
