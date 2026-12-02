using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>The tags of files in <see cref="TagService"/>: read, changed, and added to listed items.</summary>
public sealed partial class TagService
{
    /// <returns>null when the path is not an existing file of the library.</returns>
    public async Task<FileTags?> GetFileTagsAsync(string? relativePath, CancellationToken cancellationToken = default)
    {
        if (!TryResolveFile(relativePath, out var fullPath))
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tagIds = await db
            .FileTags.Where(l => l.File!.FullName == fullPath)
            .Select(l => l.TagId)
            .ToListAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        return ToFileTags(graph, paths.ToRelative(fullPath)!, tagIds);
    }

    /// <summary>Adds and removes tags on files (TagStudio's add_tags_to_entries/remove_tags_from_entries).</summary>
    public async Task<(FileTagChangeResult? Result, IDictionary<string, string[]>? Errors)> ChangeFileTagsAsync(
        FileTagChange change,
        CancellationToken cancellationToken = default
    )
    {
        var add = (change.Add ?? []).Distinct().ToList();
        var remove = (change.Remove ?? []).Distinct().Where(id => !add.Contains(id)).ToList();
        if (ResolveFiles(change.Paths ?? [], out var files) is { } invalid)
            return (null, invalid);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        foreach (var unknown in add.Concat(remove).Where(id => !graph.Contains(id)))
            return (null, Error(add.Contains(unknown) ? "add" : "remove", $"Tag {unknown} does not exist."));

        var fileIds = await indexer.IndexFilesAsync(files, cancellationToken);
        if (fileIds.Count < files.Count)
            return (null, NotIndexed(files.First(f => !fileIds.ContainsKey(f))));

        var ids = fileIds.Values.ToList();
        var added = add.Count > 0 ? await FileTagRows.AddAsync(db, ids, add, cancellationToken) : 0;
        var removed = 0;
        if (remove.Count > 0)
        {
            removed = await db
                .FileTags.Where(l => ids.Contains(l.FileId) && remove.Contains(l.TagId))
                .ExecuteDeleteAsync(cancellationToken);
        }

        if (added + removed > 0)
            InvalidateFileCounts();

        var links = (
            await db
                .FileTags.Where(l => ids.Contains(l.FileId))
                .Select(l => new { l.FileId, l.TagId })
                .ToListAsync(cancellationToken)
        ).ToLookup(l => l.FileId, l => l.TagId);
        var results = files.Select(f => ToFileTags(graph, paths.ToRelative(f)!, links[fileIds[f]])).ToList();

        return (new FileTagChangeResult(added, removed, results), null);
    }

    /// <summary>The files of a change, each once, by their full paths.</summary>
    /// <returns>The error when there are none, too many, or one is not a file of the library; else null.</returns>
    private Dictionary<string, string[]>? ResolveFiles(IReadOnlyList<string> requested, out List<string> files)
    {
        files = [];
        if (requested.Count == 0)
            return Error("paths", "Name at least one file.");
        if (requested.Count > MaxFilesPerChange)
            return Error("paths", $"At most {MaxFilesPerChange} files can be tagged at once.");

        foreach (var path in requested)
        {
            if (!TryResolveFile(path, out var fullPath))
                return Error("paths", $"“{path}” is not a file of the library.");
            files.Add(fullPath);
        }

        files = files.Distinct(LibraryPaths.PathComparer).ToList();
        return null;
    }

    private Dictionary<string, string[]> NotIndexed(string fullPath) =>
        Error(
            "paths",
            $"“{paths.ToRelative(fullPath)}” cannot be indexed (ignored, or its path is too long), "
                + $"so it cannot be tagged."
        );

    /// <summary>
    /// Fills what the index knows of the files among <paramref name="items"/>: their <see cref="LibraryItem.Tags"/>,
    /// the resolution of images and videos and the duration of videos and audio files; and for files and folders
    /// alike, whether the index has them (<see cref="LibraryItem.Indexed"/>), and what an indexed folder holds
    /// (<see cref="LibraryItem.IndexedItems"/>).
    /// </summary>
    public async Task<IReadOnlyList<LibraryItem>> AttachIndexDataAsync(
        IReadOnlyList<LibraryItem> items,
        CancellationToken cancellationToken = default
    )
    {
        var byFullName = new Dictionary<string, int>(LibraryPaths.PathComparer);
        var folderByFullName = new Dictionary<string, int>(LibraryPaths.PathComparer);
        for (var i = 0; i < items.Count; i++)
        {
            if (paths.TryResolve(items[i].Path, out var fullPath))
                (items[i].Kind == ItemKind.Directory ? folderByFullName : byFullName)[fullPath] = i;
        }

        if (byFullName.Count == 0 && folderByFullName.Count == 0)
            return items;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var result = items
            .Select(i =>
                i.Kind == ItemKind.Directory ? i with { Indexed = false } : i with { Tags = [], Indexed = false }
            )
            .ToList();
        if (folderByFullName.Count > 0)
            await ItemIndexData.MarkFoldersAsync(db, folderByFullName, result, cancellationToken);
        if (byFullName.Count > 0)
            await ItemIndexData.MarkFilesAsync(db, byFullName, items, result, cancellationToken);
        return result;
    }

    /// <summary>What chips of the tags need, each once, sorted; unknown ids left out.</summary>
    public static IReadOnlyList<TagSummary> Summaries(TagGraph graph, IEnumerable<int> tagIds) =>
        TagGraph.Sort(tagIds.Distinct().Select(graph.Summary).OfType<TagSummary>());

    private static FileTags ToFileTags(TagGraph graph, string path, IEnumerable<int> tagIds)
    {
        var ids = tagIds.Distinct().ToList();
        return new FileTags(path, Summaries(graph, ids), graph.GroupByCategory(ids));
    }

    private bool TryResolveFile(string? relativePath, [NotNullWhen(true)] out string? fullPath) =>
        paths.TryResolve(relativePath, out fullPath) && File.Exists(fullPath);

    private static Dictionary<string, string[]> Error(string field, string message) => new() { [field] = [message] };
}
