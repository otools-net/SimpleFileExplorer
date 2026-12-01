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
        var folders = new List<ArchiveFolder>();
        var files = new List<ArchiveFile>();
        var inFiles = after?.InFiles ?? false;
        var from = after?.Id ?? (inFiles ? 0 : RootId);
        ArchiveSearchCursor? next = null;
        while (true)
        {
            var table = inFiles ? "Entries" : "Folders";
            var last = MaxId(connection, table);
            if (from >= last)
            {
                if (inFiles)
                    break;
                (inFiles, from) = (true, 0);
                continue;
            }
            var to = Math.Min(from + chunk, last);
            var room = limit - folders.Count - files.Count;
            using (
                var command = Command(
                    connection,
                    $"""
                    SELECT {(inFiles ? FileColumns : FolderColumns)} FROM {table}
                    WHERE Id > $from AND Id <= $to AND holds(Name, $text)
                    ORDER BY Id LIMIT $room
                    """
                )
            )
            {
                command.Parameters.AddWithValue("$from", from);
                command.Parameters.AddWithValue("$to", to);
                command.Parameters.AddWithValue("$text", text);
                command.Parameters.AddWithValue("$room", room);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    if (inFiles)
                        files.Add(ReadFile(reader));
                    else
                        folders.Add(ReadFolder(reader));
                }
            }
            if (folders.Count + files.Count >= limit)
            {
                // Full: the next page starts after the last one found (the rest of this range is looked at again).
                next = new ArchiveSearchCursor(inFiles, inFiles ? files[^1].Id : folders[^1].Id);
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
            [.. folders.Select(folder => (folder, PathOf(connection, folder.ParentId, paths)))],
            [.. files.Select(file => (file, PathOf(connection, file.FolderId, paths)))],
            next
        );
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
        var folders = new List<ArchiveFolder>();
        var files = new List<ArchiveFile>();
        var inFiles = after?.InFiles ?? false;
        var (name, id) = (after?.Name ?? "", after?.Id ?? 0);
        while (true)
        {
            var (table, parent) = inFiles ? ("Entries", "FolderId") : ("Folders", "ParentId");
            // The range's end: the chunk-th name after the cursor (on the index alone); none, the folder's end.
            (string Name, long Id)? end = null;
            using (
                var command = Command(
                    connection,
                    $"""
                    SELECT Name, Id FROM {table} WHERE {parent} = $folder AND (Name, Id) > ($name, $id)
                    ORDER BY Name, Id LIMIT 1 OFFSET $skip
                    """
                )
            )
            {
                command.Parameters.AddWithValue("$folder", folderId);
                command.Parameters.AddWithValue("$name", name);
                command.Parameters.AddWithValue("$id", id);
                command.Parameters.AddWithValue("$skip", chunk - 1);
                using var reader = command.ExecuteReader();
                if (reader.Read())
                    end = (reader.GetString(0), reader.GetInt64(1));
            }
            using (
                var command = Command(
                    connection,
                    $"""
                    SELECT {(inFiles ? FileColumns : FolderColumns)} FROM {table}
                    WHERE {parent} = $folder AND (Name, Id) > ($name, $id) {(
                        end is null ? "" : "AND (Name, Id) <= ($endName, $endId)"
                    )}
                        AND holds(Name, $text)
                    ORDER BY Name, Id LIMIT $room
                    """
                )
            )
            {
                command.Parameters.AddWithValue("$folder", folderId);
                command.Parameters.AddWithValue("$name", name);
                command.Parameters.AddWithValue("$id", id);
                command.Parameters.AddWithValue("$endName", end?.Name ?? "");
                command.Parameters.AddWithValue("$endId", end?.Id ?? 0);
                command.Parameters.AddWithValue("$text", text);
                command.Parameters.AddWithValue("$room", limit - folders.Count - files.Count);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    if (inFiles)
                        files.Add(ReadFile(reader));
                    else
                        folders.Add(ReadFolder(reader));
                }
            }
            if (folders.Count + files.Count >= limit)
            {
                // Full: the next page starts after the last one found.
                var next = inFiles
                    ? new ArchiveCursor(true, files[^1].Name, files[^1].Id)
                    : new ArchiveCursor(false, folders[^1].Name, folders[^1].Id);
                return new ArchivePage(folders, files, next);
            }
            if (end is { } reached)
                (name, id) = reached;
            else if (inFiles)
                return new ArchivePage(folders, files, null);
            else
                (inFiles, name, id) = (true, "", 0);
            if (started.Elapsed >= budget)
                return new ArchivePage(folders, files, new ArchiveCursor(inFiles, name, id));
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
