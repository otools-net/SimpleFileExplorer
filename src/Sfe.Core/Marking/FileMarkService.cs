using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// Each account's favourites and ratings of the library's files (agents/docs/features/favourites-and-ratings.md):
/// kept on the index's rows, so a file not indexed yet is indexed (its folder only) before it is marked.
/// </summary>
public sealed class FileMarkService(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    DirectoryIndexer indexer
)
{
    /// <summary>Most files one change may name.</summary>
    public const int MaxFilesPerChange = 1000;

    /// <summary>Marks or unmarks files for the account <paramref name="userId"/>.</summary>
    public async Task<FileMarkResult> SetAsync(
        int userId,
        FileMarkChange change,
        CancellationToken cancellationToken = default
    )
    {
        if (Validate(change) is { } invalid)
            return new FileMarkResult(null, invalid);
        if (ResolveFiles(change.Paths, out var files) is { } unknown)
            return new FileMarkResult(null, unknown);

        var fileIds = await indexer.IndexFilesAsync(files, cancellationToken);
        if (files.FirstOrDefault(f => !fileIds.ContainsKey(f)) is { } notIndexed)
            return new FileMarkResult(null, Error("paths", NotIndexed(notIndexed)));

        var rows = await ApplyAsync(userId, fileIds.Values.ToList(), change, cancellationToken);
        return new FileMarkResult([.. files.Select(f => View(f, rows.GetValueOrDefault(fileIds[f])))]);
    }

    /// <summary>
    /// The account's favourites and ratings of the files among <paramref name="items"/>, read in one query; the
    /// others as they were.
    /// </summary>
    public async Task<IReadOnlyList<LibraryItem>> AttachAsync(
        int userId,
        IReadOnlyList<LibraryItem> items,
        CancellationToken cancellationToken = default
    )
    {
        var byFullName = new Dictionary<string, int>(LibraryPaths.PathComparer);
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].Kind != ItemKind.Directory && paths.TryResolve(items[i].Path, out var fullPath))
                byFullName[fullPath] = i;
        }
        if (byFullName.Count == 0)
            return items;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var names = byFullName.Keys.ToList();
        var marks = await db
            .FileMarks.Where(m => m.UserId == userId && names.Contains(m.File!.FullName))
            .Select(m => new
            {
                m.File!.FullName,
                m.Favourite,
                m.Rating,
            })
            .ToListAsync(cancellationToken);
        var result = items.ToList();
        foreach (var mark in marks)
        {
            if (byFullName.TryGetValue(mark.FullName, out var index))
                result[index] = result[index] with { Favourite = mark.Favourite ? true : null, Rating = mark.Rating };
        }
        return result;
    }

    /// <summary>
    /// Writes the change; a second attempt when another request of the account made one of the rows first.
    /// </summary>
    private async Task<Dictionary<int, FileMark>> ApplyAsync(
        int userId,
        List<int> fileIds,
        FileMarkChange change,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            try
            {
                return await FileMarkRows.ApplyAsync(
                    db,
                    userId,
                    fileIds,
                    change.Favourite,
                    change.Rating,
                    cancellationToken
                );
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Another request of the account marked one of the files at the same time: read its rows again.
            }
        }
    }

    private static Dictionary<string, string[]>? Validate(FileMarkChange change)
    {
        if (change.Favourite is null && change.Rating is null)
            return Error("favourite", "Say whether the files are favourites, or give them a rating.");
        if (change.Rating is < 0 or > FileMark.MaxRating)
            return Error("rating", $"A rating is a number of stars from 1 to {FileMark.MaxRating}, or 0 for none.");
        if (change.Paths.Count == 0)
            return Error("paths", "Name at least one file.");
        if (change.Paths.Count > MaxFilesPerChange)
            return Error("paths", $"At most {MaxFilesPerChange} files can be marked at once.");
        return null;
    }

    /// <summary>The files of a change, each once, by their full paths; the error when one is not a file.</summary>
    private Dictionary<string, string[]>? ResolveFiles(IReadOnlyList<string> requested, out List<string> files)
    {
        files = [];
        foreach (var path in requested)
        {
            if (!paths.TryResolve(path, out var fullPath) || !File.Exists(fullPath))
                return Error("paths", $"“{path}” is not a file of the library.");
            files.Add(fullPath);
        }

        files = files.Distinct(LibraryPaths.PathComparer).ToList();
        return null;
    }

    private FileMarkView View(string fullPath, FileMark? row) =>
        new(paths.ToRelative(fullPath)!, row?.Favourite ?? false, row?.Rating);

    private string NotIndexed(string fullPath) =>
        $"“{paths.ToRelative(fullPath)}” cannot be indexed (ignored, or its path is too long), so it cannot be marked.";

    private static Dictionary<string, string[]> Error(string field, string message) => new() { [field] = [message] };
}
