using Microsoft.Data.Sqlite;

namespace Otools.Net.Sfe.Core.Files.Compression.Catalogs;

/// <summary>The files of a whole archive chosen by their name, with their paths: a comic book's pages.</summary>
public sealed partial class ArchiveCatalog
{
    /// <summary>
    /// The files of the archive whose name <paramref name="wanted"/> takes, in the order of the list, each with its
    /// whole path: at most <paramref name="limit"/> of them, among the first <paramref name="scanned"/> files of the
    /// list (one query on the primary key: the cost is bounded whatever the archive holds). <c>Whole</c> is false when
    /// either bound cut the list.
    /// </summary>
    public (IReadOnlyList<(ArchiveFile File, string Path)> Files, bool Whole) FilesNamed(
        Func<string, bool> wanted,
        int limit,
        int scanned
    )
    {
        using var connection = Open();
        using var command = Command(
            connection,
            $"SELECT {FileColumns} FROM Entries WHERE Kind = 0 ORDER BY Id LIMIT $scanned"
        );
        command.Parameters.AddWithValue("$scanned", scanned + 1);
        var files = new List<ArchiveFile>();
        var seen = 0;
        var whole = true;
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var file = ReadFile(reader);
                var taken = ++seen <= scanned && wanted(file.Name);
                if (seen > scanned || (taken && files.Count == limit))
                {
                    whole = false;
                    break;
                }
                if (taken)
                    files.Add(file);
            }
        }

        var folders = new Dictionary<long, string>();
        return (
            [.. files.Select(file => (file, Join(FolderPath(connection, file.FolderId, folders), file.Name)))],
            whole
        );
    }

    private static string Join(string folder, string name) => folder.Length == 0 ? name : $"{folder}/{name}";

    /// <summary>
    /// A folder's whole path, from the paths already known (<paramref name="known"/>, filled on the way): each folder
    /// is looked up once, however many files it holds.
    /// </summary>
    private static string FolderPath(SqliteConnection connection, long id, Dictionary<long, string> known)
    {
        if (id == RootId)
            return string.Empty;
        if (known.TryGetValue(id, out var path))
            return path;
        var way = new List<ArchiveFolder>();
        var folder = FolderOf(connection, id);
        // A loop rather than a recursion: an archive's tree may be thousands deep.
        while (folder is not null && folder.Id != RootId && !known.ContainsKey(folder.Id) && way.Count <= folder.Depth)
        {
            way.Add(folder);
            folder = FolderOf(connection, folder.ParentId);
        }

        var above = folder is null || folder.Id == RootId ? string.Empty : known.GetValueOrDefault(folder.Id, "");
        for (var i = way.Count - 1; i >= 0; i--)
        {
            above = Join(above, way[i].Name);
            known[way[i].Id] = above;
        }
        return known.GetValueOrDefault(id, above);
    }
}
