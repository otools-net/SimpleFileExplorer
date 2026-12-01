using Microsoft.Data.Sqlite;

namespace Otools.Net.Sfe.Core.Files.Compression;

/// <summary>Searching a catalog's names: the whole archive, or one folder.</summary>
public sealed partial class ArchiveCatalog
{
    /// <summary>Ids looked through at once by a search: one range of the primary key per query.</summary>
    public const int SearchChunk = 20_000;

    /// <summary>
    /// Folders and files whose name holds <paramref name="text"/> (any case, any letters), after
    /// <paramref name="after"/>: the catalog is looked through by ranges of ids, so a page costs
    /// <paramref name="budget"/> at most whatever the archive holds; a page cut short by it has fewer than
    /// <paramref name="limit"/> and a <c>Next</c> to go on.
    /// <paramref name="chunk"/>: ids per query (tests make it small).
    /// </summary>
    public ArchiveSearchPage Search(
        string text,
        ArchiveSearchCursor? after,
        int limit,
        TimeSpan budget,
        int chunk = SearchChunk
    )
    {
        using var connection = Open();
        AddHolds(connection);
        var started = System.Diagnostics.Stopwatch.StartNew();
        var found = new Found();
        var inFiles = after?.InFiles ?? false;
        var from = after?.Id ?? (inFiles ? 0 : RootId);
        ArchiveSearchCursor? next = null;
        while (true)
        {
            var last = MaxId(connection, inFiles ? "Entries" : "Folders");
            if (from >= last)
            {
                if (inFiles)
                    break;
                (inFiles, from) = (true, 0);
                continue;
            }
            var to = Math.Min(from + chunk, last);
            found.Read(SearchRange(connection, inFiles, (from, to), text, limit - found.Count), inFiles);
            if (found.Count >= limit)
            {
                // Full: the next page starts after the last one found (the rest of this range is looked at again).
                next = new ArchiveSearchCursor(inFiles, inFiles ? found.Files[^1].Id : found.Folders[^1].Id);
                break;
            }
            from = to;
            if (started.Elapsed >= budget)
            {
                next = new ArchiveSearchCursor(inFiles, from);
                break;
            }
        }

        var paths = new Dictionary<long, string>();
        return new ArchiveSearchPage(
            [.. found.Folders.Select(folder => (folder, PathOf(connection, folder.ParentId, paths)))],
            [.. found.Files.Select(file => (file, PathOf(connection, file.FolderId, paths)))],
            next
        );
    }

    /// <summary>
    /// The rows of ids in <paramref name="ids"/> (after its start, up to its end) whose name holds the text.
    /// </summary>
    private static SqliteCommand SearchRange(
        SqliteConnection connection,
        bool inFiles,
        (long From, long To) ids,
        string text,
        int room
    )
    {
        var command = Command(
            connection,
            $"""
            SELECT {(inFiles ? FileColumns : FolderColumns)} FROM {(inFiles ? "Entries" : "Folders")}
            WHERE Id > $from AND Id <= $to AND holds(Name, $text)
            ORDER BY Id LIMIT $room
            """
        );
        command.Parameters.AddWithValue("$from", ids.From);
        command.Parameters.AddWithValue("$to", ids.To);
        command.Parameters.AddWithValue("$text", text);
        command.Parameters.AddWithValue("$room", room);
        return command;
    }

    /// <summary>
    /// The folders, then the files, right inside folder <paramref name="folderId"/> whose name holds
    /// <paramref name="text"/> (as <see cref="Search"/>), in the folder's order, after <paramref name="after"/>: the
    /// folder's index is looked through by ranges of <paramref name="chunk"/> names, so a page costs
    /// <paramref name="budget"/> at most however big the folder; a page cut short by it has fewer than
    /// <paramref name="limit"/> and a <c>Next</c> to go on.
    /// </summary>
    public ArchivePage FindIn(
        long folderId,
        string text,
        ArchiveCursor? after,
        int limit,
        TimeSpan budget,
        int chunk = SearchChunk
    )
    {
        using var connection = Open();
        AddHolds(connection);
        var started = System.Diagnostics.Stopwatch.StartNew();
        var found = new Found();
        var inFiles = after?.InFiles ?? false;
        var (name, id) = (after?.Name ?? "", after?.Id ?? 0);
        while (true)
        {
            var range = new FolderRange(folderId, inFiles, name, id);
            // The range's end: the chunk-th name after the cursor (on the index alone); none, the folder's end.
            var end = RangeEnd(connection, range, chunk);
            found.Read(FindInRange(connection, range, end, text, limit - found.Count), inFiles);
            if (found.Count >= limit)
            {
                // Full: the next page starts after the last one found.
                var next = inFiles
                    ? new ArchiveCursor(true, found.Files[^1].Name, found.Files[^1].Id)
                    : new ArchiveCursor(false, found.Folders[^1].Name, found.Folders[^1].Id);
                return new ArchivePage(found.Folders, found.Files, next);
            }
            if (end is { } reached)
                (name, id) = reached;
            else if (inFiles)
                return new ArchivePage(found.Folders, found.Files, null);
            else
                (inFiles, name, id) = (true, "", 0);
            if (started.Elapsed >= budget)
                return new ArchivePage(found.Folders, found.Files, new ArchiveCursor(inFiles, name, id));
        }
    }

    /// <summary>Where <see cref="FindIn"/> looks: one folder's folders or files, after a name and id.</summary>
    private sealed record FolderRange(long FolderId, bool InFiles, string Name, long Id)
    {
        public string Table => InFiles ? "Entries" : "Folders";
        public string Parent => InFiles ? "FolderId" : "ParentId";
    }

    /// <summary>The <paramref name="chunk"/>-th name after the range's start; null past the folder's end.</summary>
    private static (string Name, long Id)? RangeEnd(SqliteConnection connection, FolderRange range, int chunk)
    {
        using var command = Command(
            connection,
            $"""
            SELECT Name, Id FROM {range.Table} WHERE {range.Parent} = $folder AND (Name, Id) > ($name, $id)
            ORDER BY Name, Id LIMIT 1 OFFSET $skip
            """
        );
        command.Parameters.AddWithValue("$folder", range.FolderId);
        command.Parameters.AddWithValue("$name", range.Name);
        command.Parameters.AddWithValue("$id", range.Id);
        command.Parameters.AddWithValue("$skip", chunk - 1);
        using var reader = command.ExecuteReader();
        return reader.Read() ? (reader.GetString(0), reader.GetInt64(1)) : null;
    }

    /// <summary>The rows of the range, up to <paramref name="end"/>, whose name holds the text.</summary>
    private static SqliteCommand FindInRange(
        SqliteConnection connection,
        FolderRange range,
        (string Name, long Id)? end,
        string text,
        int room
    )
    {
        var command = Command(
            connection,
            $"""
            SELECT {(range.InFiles ? FileColumns : FolderColumns)} FROM {range.Table}
            WHERE {range.Parent} = $folder AND (Name, Id) > ($name, $id) {(
                end is null ? "" : "AND (Name, Id) <= ($endName, $endId)"
            )}
                AND holds(Name, $text)
            ORDER BY Name, Id LIMIT $room
            """
        );
        command.Parameters.AddWithValue("$folder", range.FolderId);
        command.Parameters.AddWithValue("$name", range.Name);
        command.Parameters.AddWithValue("$id", range.Id);
        command.Parameters.AddWithValue("$endName", end?.Name ?? "");
        command.Parameters.AddWithValue("$endId", end?.Id ?? 0);
        command.Parameters.AddWithValue("$text", text);
        command.Parameters.AddWithValue("$room", room);
        return command;
    }

    /// <summary>The folders and files a search page has found so far.</summary>
    private sealed class Found
    {
        public List<ArchiveFolder> Folders { get; } = [];
        public List<ArchiveFile> Files { get; } = [];
        public int Count => Folders.Count + Files.Count;

        /// <summary>Runs <paramref name="command"/> (then disposes it) and keeps the rows it reads.</summary>
        public void Read(SqliteCommand command, bool inFiles)
        {
            using (command)
            {
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    if (inFiles)
                        Files.Add(ReadFile(reader));
                    else
                        Folders.Add(ReadFolder(reader));
                }
            }
        }
    }

    /// <summary><c>holds(name, part)</c>: any case, any letters (SQLite's NOCASE folds A–Z only).</summary>
    private static void AddHolds(SqliteConnection connection) =>
        connection.CreateFunction(
            "holds",
            (string name, string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase),
            isDeterministic: true
        );

    private static long MaxId(SqliteConnection connection, string table)
    {
        using var command = Command(connection, $"SELECT coalesce(max(Id), 0) FROM {table}");
        return command.ExecuteScalar() is long id ? id : 0;
    }

    /// <summary>
    /// Folders named at most in a search result's <c>where</c>: deeper, its start is "…/" (the result's folder id opens
    /// it).
    /// </summary>
    public const int WhereLevels = 8;

    /// <summary>
    /// A folder's path for a search result: whole up to <see cref="WhereLevels"/> folders, else its last ones after
    /// "…/" (a result 10 000 folders down costs 8 lookups, not 10 000); kept in <paramref name="known"/> for the page.
    /// </summary>
    private static string PathOf(SqliteConnection connection, long id, Dictionary<long, string> known)
    {
        if (known.TryGetValue(id, out var cached))
            return cached;
        var names = new List<string>();
        var folder = FolderOf(connection, id);
        for (
            ;
            folder is not null && folder.Id != RootId && names.Count < WhereLevels;
            folder = FolderOf(connection, folder.ParentId)
        )
        {
            names.Add(folder.Name);
        }

        names.Reverse();
        var path = string.Join('/', names);
        if (folder is not null && folder.Id != RootId)
            path = $"…/{path}";
        return known[id] = path;
    }
}
