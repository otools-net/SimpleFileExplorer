using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// The files a change of favourites or ratings names: files of the library, each once, indexed first when they are
/// not yet (their folder only), since both are kept on the index's rows.
/// </summary>
public sealed class MarkTargets(LibraryPaths paths, DirectoryIndexer indexer)
{
    /// <summary>Most files one change may name.</summary>
    public const int MaxFilesPerChange = 1000;

    /// <summary>
    /// The full path and index id of each file named, in their order; the errors when one is not a file that can be.
    /// <paramref name="unindexable"/> ends the error said of a file that can't be indexed: what it can't have then.
    /// </summary>
    internal async Task<(List<(string FullPath, int Id)>? Files, Dictionary<string, string[]>? Errors)> IndexAsync(
        IReadOnlyList<string> requested,
        CancellationToken cancellationToken,
        string unindexable = "So it can't be a favourite or have a rating."
    )
    {
        if (requested.Count == 0)
            return (null, Error("paths", "Name at least one file."));
        if (requested.Count > MaxFilesPerChange)
            return (null, Error("paths", $"At most {MaxFilesPerChange} files can be changed at once."));

        var files = new List<string>();
        foreach (var path in requested)
        {
            if (!paths.TryResolve(path, out var fullPath) || !File.Exists(fullPath))
                return (null, Error("paths", $"“{path}” is not a file of the library."));
            files.Add(fullPath);
        }

        files = files.Distinct(LibraryPaths.PathComparer).ToList();
        var ids = await indexer.IndexFilesAsync(files, cancellationToken);
        if (files.FirstOrDefault(f => !ids.ContainsKey(f)) is { } notIndexed)
        {
            return (
                null,
                Error(
                    "paths",
                    $"“{paths.ToRelative(notIndexed)}” cannot be indexed, because it is ignored or its path is too "
                        + $"long. {unindexable}"
                )
            );
        }

        return ([.. files.Select(f => (f, ids[f]))], null);
    }

    /// <summary>The path of a file, relative to the library.</summary>
    internal string Relative(string fullPath) => paths.ToRelative(fullPath)!;

    internal static Dictionary<string, string[]> Error(string field, string message) => new() { [field] = [message] };
}
