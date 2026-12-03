using System.Globalization;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Core.Files.Compression.Reading;

namespace Otools.Net.Sfe.Core.Files.Compression.Catalogs;

/// <summary>
/// An archive's list of entries, read once into a SQLite file so that every later question (a folder's page, its
/// totals, the way to it, one entry) is an indexed query: its cost follows the page, never the archive
/// (agents/docs/features/archive-reading.md, "Catalogs"). Folders are rows by id with their parent: a path
/// is never stored whole, however deep. Every walk over depth is a loop: a tree 10 000 deep has no recursion to
/// overflow.
/// </summary>
public sealed partial class ArchiveCatalog(string path, bool inMemory = false)
{
    /// <summary>
    /// Changes with the schema: catalogs of another version are made again, never read (2: zip ciphers, CRC; 3: the
    /// index of encrypted files, asked on every page).
    /// </summary>
    public const int Version = 3;

    /// <summary>The root folder's id (its parent is 0, no folder).</summary>
    public const long RootId = 1;

    /// <summary>Entries kept in the left-out list; past it they are only counted.</summary>
    public const int MaxLeftOutListed = 1000;

    private const int BatchRows = 10_000;
    private const int FolderCacheCount = 200_000;

    /// <summary>The catalog's SQLite file (or, in memory, its database's name).</summary>
    public string Path { get; } = path;

    /// <summary>
    /// Held in memory (a shared-cache SQLite database named <see cref="Path"/>), never on disk: the list of an archive
    /// whose names are encrypted. It lives while the connection <see cref="BuildInMemory"/> answered stays open.
    /// </summary>
    public bool InMemory { get; } = inMemory;

    /// <summary>What the catalog holds (its format, entries and folders) and whether its list is whole.</summary>
    public ArchiveCatalogSummary Summary()
    {
        using var connection = Open();
        var info = new Dictionary<string, string?>();
        using (var reader = Command(connection, "SELECT Key, Value FROM Info").ExecuteReader())
        {
            while (reader.Read())
                info[reader.GetString(0)] = reader.IsDBNull(1) ? null : reader.GetString(1);
        }

        return new ArchiveCatalogSummary(
            Enum.Parse<ArchiveFormat>(info["format"]!),
            long.Parse(info["entries"]!, CultureInfo.InvariantCulture),
            long.Parse(info["folders"]!, CultureInfo.InvariantCulture),
            long.Parse(info["leftOut"]!, CultureInfo.InvariantCulture),
            info["complete"] == "1",
            info.GetValueOrDefault("stopped"),
            info.GetValueOrDefault("needsPassword") == "1"
        );
    }

    /// <summary>
    /// Whether the file at <paramref name="catalogPath"/> is a whole catalog of this <see cref="Version"/>.
    /// </summary>
    public static bool IsCurrent(string catalogPath)
    {
        if (!File.Exists(catalogPath))
            return false;
        try
        {
            using var connection = Connect(catalogPath, SqliteOpenMode.ReadOnly, inMemory: false);
            return Command(connection, "SELECT Value FROM Info WHERE Key = 'version'").ExecuteScalar() as string
                == Version.ToString(CultureInfo.InvariantCulture);
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    /// <summary>The folder of that id; null when there is none.</summary>
    public ArchiveFolder? Folder(long id)
    {
        using var connection = Open();
        return FolderOf(connection, id);
    }

    /// <summary>
    /// The folder at <paramref name="folderPath"/> (<c>/</c>-separated, empty = the root), segment by segment: as
    /// written, else in any case; null when there is none.
    /// </summary>
    public long? FindFolder(string folderPath)
    {
        using var connection = Open();
        using var exact = Command(
            connection,
            "SELECT Id FROM Folders WHERE ParentId = $parent AND Name = $name COLLATE BINARY LIMIT 1"
        );
        using var anyCase = Command(
            connection,
            "SELECT Id FROM Folders WHERE ParentId = $parent AND Name = $name ORDER BY Id LIMIT 1"
        );
        var id = RootId;
        foreach (var segment in folderPath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var found = Scalar(exact, id, segment) ?? Scalar(anyCase, id, segment);
            if (found is null)
                return null;
            id = found.Value;
        }
        return id;

        static long? Scalar(SqliteCommand command, long parent, string name)
        {
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$parent", parent);
            command.Parameters.AddWithValue("$name", name);
            return command.ExecuteScalar() is long value ? value : null;
        }
    }

    /// <summary>
    /// The file at <paramref name="filePath"/> (<c>/</c>-separated, as <see cref="FindFolder"/>; its name as written,
    /// else in any case); null when there is none, or it is a folder.
    /// </summary>
    public ArchiveFile? FindFile(string filePath)
    {
        var slash = filePath.TrimEnd('/').LastIndexOf('/');
        var name = filePath.TrimEnd('/')[(slash + 1)..];
        if (name.Length == 0 || FindFolder(slash < 0 ? "" : filePath[..slash]) is not { } folder)
            return null;
        using var connection = Open();
        foreach (var match in new[] { "COLLATE BINARY", "ORDER BY Id" })
        {
            using var command = Command(
                connection,
                $"SELECT {FileColumns} FROM Entries WHERE FolderId = $folder AND Name = $name {match} LIMIT 1"
            );
            command.Parameters.AddWithValue("$folder", folder);
            command.Parameters.AddWithValue("$name", name);
            using var reader = command.ExecuteReader();
            if (reader.Read())
                return ReadFile(reader);
        }
        return null;
    }

    /// <summary>
    /// The way to folder <paramref name="id"/>: its <paramref name="last"/> nearest folders (itself included), and how
    /// many sit between them and the root. Costs <paramref name="last"/> lookups, never the depth.
    /// </summary>
    public ArchiveTrail? Trail(long id, int last)
    {
        using var connection = Open();
        var folders = new List<ArchiveFolder>();
        var folder = FolderOf(connection, id);
        if (folder is null)
            return null;
        var depth = folder.Depth;
        while (folder is not null && folder.Id != RootId && folders.Count < last)
        {
            folders.Add(folder);
            folder = FolderOf(connection, folder.ParentId);
        }
        folders.Reverse();
        return new ArchiveTrail(depth - folders.Count, folders);
    }

    /// <summary>
    /// The whole path of folder <paramref name="id"/> (<c>/</c>-separated, empty for the root): one lookup per level.
    /// </summary>
    public string? PathOf(long id)
    {
        using var connection = Open();
        var names = new List<string>();
        var folder = FolderOf(connection, id);
        if (folder is null)
            return null;
        for (var guard = folder.Depth; folder is not null && folder.Id != RootId && guard >= 0; guard--)
        {
            names.Add(folder.Name);
            folder = FolderOf(connection, folder.ParentId);
        }
        names.Reverse();
        return string.Join('/', names);
    }

    /// <summary>
    /// A page of folder <paramref name="folderId"/>: its folders, then its files, by name (any case), after
    /// <paramref name="after"/>. One indexed range per part: the same cost on the first page as on the ten-thousandth.
    /// </summary>
    public ArchivePage Children(long folderId, ArchiveCursor? after, int limit)
    {
        using var connection = Open();
        var folders = new List<ArchiveFolder>();
        var files = new List<ArchiveFile>();
        if (after is null || !after.InFiles)
        {
            using var command = Command(
                connection,
                $"""
                SELECT {FolderColumns} FROM Folders
                WHERE ParentId = $parent AND (Name, Id) > ($name, $id)
                ORDER BY Name, Id LIMIT $limit
                """
            );
            command.Parameters.AddWithValue("$parent", folderId);
            command.Parameters.AddWithValue("$name", after?.Name ?? "");
            command.Parameters.AddWithValue("$id", after?.Id ?? 0);
            command.Parameters.AddWithValue("$limit", limit + 1);
            using var reader = command.ExecuteReader();
            while (reader.Read())
                folders.Add(ReadFolder(reader));
            if (folders.Count > limit)
            {
                folders.RemoveAt(limit);
                return new ArchivePage(folders, files, new ArchiveCursor(false, folders[^1].Name, folders[^1].Id));
            }
            after = null;
        }

        using (
            var command = Command(
                connection,
                $"""
                SELECT {FileColumns} FROM Entries
                WHERE FolderId = $folder AND (Name, Id) > ($name, $id)
                ORDER BY Name, Id LIMIT $limit
                """
            )
        )
        {
            command.Parameters.AddWithValue("$folder", folderId);
            command.Parameters.AddWithValue("$name", after?.Name ?? "");
            command.Parameters.AddWithValue("$id", after?.Id ?? 0);
            command.Parameters.AddWithValue("$limit", limit - folders.Count + 1);
            using var reader = command.ExecuteReader();
            while (reader.Read())
                files.Add(ReadFile(reader));
        }
        if (files.Count > limit - folders.Count)
        {
            files.RemoveAt(files.Count - 1);
            // The folders filled the page: the next one starts at the first file.
            var next =
                files.Count == 0
                    ? new ArchiveCursor(true, "", 0)
                    : new ArchiveCursor(true, files[^1].Name, files[^1].Id);
            return new ArchivePage(folders, files, next);
        }
        return new ArchivePage(folders, files, null);
    }

    /// <summary>The file of that id; null when there is none.</summary>
    public ArchiveFile? Entry(long id)
    {
        using var connection = Open();
        using var command = Command(connection, $"SELECT {FileColumns} FROM Entries WHERE Id = $id");
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadFile(reader) : null;
    }

    /// <summary>
    /// The smallest encrypted file: what a password is tried on (all of it read, its checks included).
    /// </summary>
    public ArchiveFile? SmallestEncrypted()
    {
        using var connection = Open();
        using var command = Command(
            connection,
            $"SELECT {FileColumns} FROM Entries WHERE Encrypted = 1 AND Kind = 0 ORDER BY Size, Id LIMIT 1"
        );
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadFile(reader) : null;
    }

    /// <summary>The first entries left out (refused names, too deep), with why.</summary>
    public IReadOnlyList<(string Name, string Reason)> LeftOut()
    {
        using var connection = Open();
        using var reader = Command(connection, "SELECT Name, Reason FROM LeftOut ORDER BY rowid").ExecuteReader();
        var list = new List<(string, string)>();
        while (reader.Read())
            list.Add((reader.GetString(0), reader.GetString(1)));
        return list;
    }

    private const string FolderColumns = "Id, ParentId, Name, Depth, Time, Folders, Files, AllFiles, Size, Packed";
    private const string FileColumns =
        "Id, FolderId, Name, Kind, Size, Packed, Time, Encrypted, Locator, Method, Crc, Cipher, CipherInfo";

    private static ArchiveFolder? FolderOf(SqliteConnection connection, long id)
    {
        using var command = Command(connection, $"SELECT {FolderColumns} FROM Folders WHERE Id = $id");
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadFolder(reader) : null;
    }

    private static ArchiveFolder ReadFolder(SqliteDataReader reader) =>
        new(
            reader.GetInt64(0),
            reader.GetInt64(1),
            reader.GetString(2),
            reader.GetInt32(3),
            TimeOf(reader, 4),
            reader.GetInt64(5),
            reader.GetInt64(6),
            reader.GetInt64(7),
            ToLong(reader.GetDouble(8)),
            ToLong(reader.GetDouble(9))
        );

    private static ArchiveFile ReadFile(SqliteDataReader reader)
    {
        var name = reader.GetString(2);
        var entry = new ArchiveEntry(
            name,
            (ArchiveEntryKind)reader.GetInt32(3),
            reader.GetInt64(4),
            reader.GetInt64(5),
            TimeOf(reader, 6),
            reader.GetInt64(7) != 0,
            reader.GetInt64(8),
            reader.GetInt32(9),
            (uint)reader.GetInt64(10),
            (ZipCipher)reader.GetInt32(11),
            reader.GetInt32(12)
        );
        return new ArchiveFile(reader.GetInt64(0), reader.GetInt64(1), name, entry);
    }

    private static DateTime? TimeOf(SqliteDataReader reader, int column) =>
        reader.IsDBNull(column) ? null : new DateTime(reader.GetInt64(column), DateTimeKind.Unspecified);

    /// <summary>Totals are kept as REAL: sizes a hostile directory claims can't overflow a sum.</summary>
    private static long ToLong(double value) => value >= long.MaxValue ? long.MaxValue : (long)value;

    private SqliteConnection Open() =>
        Connect(Path, InMemory ? SqliteOpenMode.Memory : SqliteOpenMode.ReadOnly, InMemory);

    private static SqliteConnection Connect(string source, SqliteOpenMode mode, bool inMemory)
    {
        // Not pooled: a catalog is opened per question, and a pooled handle would keep the file locked for its
        // eviction.
        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = source,
                Mode = mode,
                Cache = inMemory ? SqliteCacheMode.Shared : SqliteCacheMode.Default,
                Pooling = false,
            }.ToString()
        );
        connection.Open();
        return connection;
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        return command;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = Command(connection, sql);
        command.ExecuteNonQuery();
    }
}
