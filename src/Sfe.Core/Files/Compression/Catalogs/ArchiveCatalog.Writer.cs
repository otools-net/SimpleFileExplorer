using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Otools.Net.Sfe.Core.Files.Compression.Catalogs;

/// <summary>The writer that fills a catalog.</summary>
public sealed partial class ArchiveCatalog
{
    /// <summary>
    /// Fills a catalog: entries in batches, folders found by a stack of the last path and a bounded cache.
    /// </summary>
    private sealed class Writer
    {
        private readonly SqliteConnection _connection;
        private readonly int _maxDepth;
        private readonly SqliteCommand _insertFolder,
            _findFolder,
            _folderTime,
            _insertEntry,
            _insertLeftOut;
        private readonly Dictionary<(long Parent, string Name), long> _folders = [];

        // The _folders of the last entry's path: archives list entries folder by folder, so most entries reuse it.
        private readonly List<string> _stackNames = [];
        private readonly List<long> _stackIds = [];
        private SqliteTransaction _transaction;

        public long Entries { get; private set; }
        public long LeftOut { get; private set; }

        public Writer(SqliteConnection connection, int maxDepth)
        {
            _connection = connection;
            _maxDepth = maxDepth;
            _transaction = _connection.BeginTransaction();
            _insertFolder = Prepare(
                "INSERT INTO Folders (ParentId, Name, Depth) VALUES ($parent, $name, $depth) RETURNING Id",
                "$parent",
                "$name",
                "$depth"
            );
            _findFolder = Prepare(
                "SELECT Id FROM Folders WHERE ParentId = $parent AND Name = $name COLLATE BINARY LIMIT 1",
                "$parent",
                "$name"
            );
            _folderTime = Prepare("UPDATE Folders SET Time = $time WHERE Id = $id", "$time", "$id");
            _insertEntry = Prepare(
                """
                INSERT INTO Entries
                    (FolderId, Name, Kind, Size, Packed, Time, Encrypted, Locator, Method, Crc, Cipher, CipherInfo)
                VALUES
                    ($folder, $name, $kind, $size, $packed, $time, $encrypted, $locator, $method, $crc, $cipher,
                    $cipherInfo)
                """,
                "$folder",
                "$name",
                "$kind",
                "$size",
                "$packed",
                "$time",
                "$encrypted",
                "$locator",
                "$method",
                "$crc",
                "$cipher",
                "$cipherInfo"
            );
            _insertLeftOut = Prepare("INSERT INTO LeftOut (Name, Reason) VALUES ($name, $reason)", "$name", "$reason");
        }

        public void Add(ArchiveEntry entry)
        {
            Entries++;
            var segments = ArchiveEntryNames.Split(entry.Name, _maxDepth, out var reason);
            if (segments is null)
            {
                // "./" and "/" folder entries name the root: nothing to list, nothing left out.
                if (entry.Kind == ArchiveEntryKind.Folder && entry.Name.Trim('/', '\\', '.').Length == 0)
                    return;
                if (LeftOut++ < MaxLeftOutListed)
                    Run(_insertLeftOut, entry.Name.Length > 1024 ? entry.Name[..1024] + "…" : entry.Name, reason!);
                return;
            }
            if (entry.Kind == ArchiveEntryKind.Folder)
            {
                var id = ResolveFolder(segments, segments.Length);
                if (entry.Time is { } time)
                    Run(_folderTime, time.Ticks, id);
                return;
            }
            var folder = ResolveFolder(segments, segments.Length - 1);
            Run(
                _insertEntry,
                folder,
                segments[^1],
                (int)entry.Kind,
                Math.Max(entry.Size, 0),
                Math.Max(entry.Packed, 0),
                entry.Time?.Ticks,
                entry.Encrypted ? 1 : 0,
                entry.Locator,
                entry.Method,
                (long)entry.Crc,
                (int)entry.Cipher,
                entry.CipherInfo
            );
        }

        public void Commit()
        {
            _transaction.Commit();
            _transaction.Dispose();
            _transaction = _connection.BeginTransaction();
        }

        /// <summary>
        /// Indexes, then the totals bottom-up one depth at a time (each level's sums are final when its parents add
        /// them).
        /// </summary>
        public void Finish(ArchiveFormat format, string? stopped, bool needsPassword)
        {
            Execute(
                """
                CREATE INDEX FoldersByParent ON Folders (ParentId, Name, Id);
                CREATE INDEX FoldersByDepth ON Folders (Depth);
                CREATE INDEX EntriesByFolder ON Entries (FolderId, Name, Id);
                CREATE INDEX EncryptedFiles ON Entries (Size, Id) WHERE Encrypted = 1 AND Kind = 0;
                UPDATE Folders SET Files = c.Count, AllFiles = c.Files, Size = c.Size, Packed = c.Packed
                FROM (SELECT FolderId, count(*) AS Count, sum(Kind = 0) AS Files,
                        total(CASE WHEN Kind = 0 THEN Size END) AS Size,
                        total(CASE WHEN Kind = 0 THEN Packed END) AS Packed
                      FROM Entries GROUP BY FolderId) AS c
                WHERE Folders.Id = c.FolderId;
                """
            );
            var deepest = Convert.ToInt32(Scalar("SELECT max(Depth) FROM Folders"), CultureInfo.InvariantCulture);
            using var roll = Prepare(
                """
                UPDATE Folders SET Folders = Folders.Folders + c.ChildCount, AllFiles = Folders.AllFiles + c.ChildFiles,
                    Size = Folders.Size + c.ChildSize, Packed = Folders.Packed + c.ChildPacked
                FROM (SELECT ParentId, count(*) AS ChildCount, sum(AllFiles) AS ChildFiles, total(Size) AS ChildSize,
                        total(Packed) AS ChildPacked
                      FROM Folders WHERE Depth = $depth GROUP BY ParentId) AS c
                WHERE Folders.Id = c.ParentId
                """,
                "$depth"
            );
            for (var depth = deepest; depth >= 1; depth--)
                Run(roll, depth);

            using var info = Prepare("INSERT INTO Info (Key, Value) VALUES ($key, $value)", "$key", "$value");
            Run(info, "version", Version.ToString(CultureInfo.InvariantCulture));
            Run(info, "format", format.ToString());
            Run(info, "entries", Entries.ToString(CultureInfo.InvariantCulture));
            Run(
                info,
                "folders",
                Convert.ToString(Scalar("SELECT count(*) - 1 FROM Folders"), CultureInfo.InvariantCulture)
            );
            Run(info, "leftOut", LeftOut.ToString(CultureInfo.InvariantCulture));
            Run(info, "complete", stopped is null ? "1" : "0");
            Run(info, "stopped", stopped);
            Run(info, "needsPassword", needsPassword ? "1" : "0");
            _transaction.Commit();
            _transaction.Dispose();
            foreach (var command in new[] { _insertFolder, _findFolder, _folderTime, _insertEntry, _insertLeftOut })
                command.Dispose();
        }

        /// <summary>
        /// The id of the folder made of the first <paramref name="count"/> segments, creating what is missing: the part
        /// shared with the last path comes from the stack, the rest from the cache, the index, or a new row.
        /// </summary>
        private long ResolveFolder(string[] segments, int count)
        {
            var common = 0;
            while (
                common < count
                && common < _stackNames.Count
                && string.Equals(segments[common], _stackNames[common], StringComparison.Ordinal)
            )
            {
                common++;
            }

            _stackNames.RemoveRange(common, _stackNames.Count - common);
            _stackIds.RemoveRange(common, _stackIds.Count - common);
            var id = common == 0 ? RootId : _stackIds[common - 1];
            for (var i = common; i < count; i++)
            {
                id = Child(id, segments[i], i + 1);
                _stackNames.Add(segments[i]);
                _stackIds.Add(id);
            }
            return id;
        }

        private long Child(long parent, string name, int depth)
        {
            if (_folders.TryGetValue((parent, name), out var id))
                return id;
            if (Run(_findFolder, parent, name) is not long found)
                found = (long)Run(_insertFolder, parent, name, depth)!;
            if (_folders.Count >= FolderCacheCount)
                _folders.Clear();
            _folders[(parent, name)] = found;
            return found;
        }

        private SqliteCommand Prepare(string sql, params string[] names)
        {
            var command = Command(_connection, sql);
            command.Transaction = _transaction;
            foreach (var name in names)
                command.Parameters.Add(new SqliteParameter { ParameterName = name });
            return command;
        }

        private object? Run(SqliteCommand command, params object?[] values)
        {
            command.Transaction = _transaction;
            for (var i = 0; i < values.Length; i++)
                command.Parameters[i].Value = values[i] ?? DBNull.Value;
            return command.ExecuteScalar();
        }

        private object? Scalar(string sql)
        {
            using var command = Command(_connection, sql);
            command.Transaction = _transaction;
            return command.ExecuteScalar();
        }

        private void Execute(string sql)
        {
            using var command = Command(_connection, sql);
            command.Transaction = _transaction;
            command.ExecuteNonQuery();
        }
    }
}
