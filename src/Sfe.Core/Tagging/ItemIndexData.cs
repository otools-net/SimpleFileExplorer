using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing.Music;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>
/// The steps of <see cref="TagService.AttachIndexDataAsync"/>: what the index knows of listed folders and files,
/// written into the listed items.
/// </summary>
internal static class ItemIndexData
{
    /// <summary>
    /// Marks the indexed folders among <paramref name="folderByFullName"/> in <paramref name="result"/>, with what each
    /// holds directly.
    /// </summary>
    /// <param name="db">The library's index.</param>
    /// <param name="folderByFullName">
    /// Place in <paramref name="result"/> of each listed folder, by its full path.
    /// </param>
    /// <param name="result">The listed items, changed in place.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public static async Task MarkFoldersAsync(
        SfeDbContext db,
        Dictionary<string, int> folderByFullName,
        List<LibraryItem> result,
        CancellationToken cancellationToken
    )
    {
        var folderNames = folderByFullName.Keys.ToList();
        var indexedFolders = await db
            .Directories.Where(d => folderNames.Contains(d.FullName))
            .Select(d => new { d.Id, d.FullName })
            .ToListAsync(cancellationToken);

        var counts = await CountItemsAsync(db, [.. indexedFolders.Select(f => f.Id)], cancellationToken);
        foreach (var folder in indexedFolders)
        {
            if (folderByFullName.TryGetValue(folder.FullName, out var index))
            {
                result[index] = result[index] with
                {
                    Indexed = true,
                    IndexedItems = counts.GetValueOrDefault(folder.Id),
                };
            }
        }
    }

    /// <summary>
    /// Marks the indexed files among <paramref name="byFullName"/> in <paramref name="result"/>, with the resolution
    /// and duration of media, their rating, their date taken, their music tags and their tags.
    /// </summary>
    /// <param name="db">The library's index.</param>
    /// <param name="byFullName">Place in <paramref name="items"/> of each listed file, by its full path.</param>
    /// <param name="items">The listed items, as listed.</param>
    /// <param name="result">The listed items, changed in place.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public static async Task MarkFilesAsync(
        SfeDbContext db,
        Dictionary<string, int> byFullName,
        IReadOnlyList<LibraryItem> items,
        List<LibraryItem> result,
        CancellationToken cancellationToken
    )
    {
        var names = byFullName.Keys.ToList();
        var links = await db
            .FileTags.Where(l => names.Contains(l.File!.FullName))
            .Select(l => new { l.File!.FullName, l.TagId })
            .ToListAsync(cancellationToken);

        // One row per indexed file (the page's files at most): its presence, its rating, and the resolution and
        // duration of media.
        var rows = await db
            .Files.Where(f => names.Contains(f.FullName))
            .Select(f => new
            {
                f.FullName,
                f.Width,
                f.Height,
                f.Duration,
                f.Rating,
                f.TakenAt,
                Music = new MusicColumns(
                    f.MusicTagsVersion,
                    f.TrackTitle,
                    f.Artist,
                    f.AlbumArtist,
                    f.Album,
                    f.TrackNumber,
                    f.DiscNumber,
                    f.ReleaseYear,
                    f.Genre
                ),
            })
            .ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            if (byFullName.TryGetValue(row.FullName, out var index))
            {
                var item = WithIndexData(result[index], items[index].Kind, row.Width, row.Height, row.Duration);
                result[index] = item with { Rating = row.Rating, TakenAt = row.TakenAt, Music = row.Music.Tags() };
            }
        }

        if (links.Count > 0)
        {
            var graph = await TagGraph.LoadAsync(db, cancellationToken);
            foreach (var file in links.GroupBy(l => l.FullName, LibraryPaths.PathComparer))
            {
                if (!byFullName.TryGetValue(file.Key, out var index))
                    continue;
                var summaries = TagService.Summaries(graph, file.Select(l => l.TagId));
                result[index] = result[index] with { Tags = summaries };
            }
        }
    }

    /// <summary>
    /// What the indexed folders hold directly: two GROUP BYs on the parent keys' indexes, never the whole tree.
    /// </summary>
    private static async Task<Dictionary<int, int>> CountItemsAsync(
        SfeDbContext db,
        List<int> ids,
        CancellationToken cancellationToken
    )
    {
        var counts = new Dictionary<int, int>();
        if (ids.Count == 0)
            return counts;

        var files = await db
            .Files.Where(f => ids.Contains(f.DirectoryId))
            .GroupBy(f => f.DirectoryId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var folders = await db
            .Directories.Where(d => d.ParentId != null && ids.Contains(d.ParentId.Value))
            .GroupBy(d => d.ParentId!.Value)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        foreach (var row in files.Concat(folders))
            counts[row.Id] = counts.GetValueOrDefault(row.Id) + row.Count;
        return counts;
    }

    /// <summary>
    /// The item marked indexed, with the resolution and duration of an image, a video or an audio file.
    /// </summary>
    private static LibraryItem WithIndexData(LibraryItem item, ItemKind kind, int? width, int? height, double? duration)
    {
        if (kind is not (ItemKind.Image or ItemKind.Video or ItemKind.Audio))
            return item with { Indexed = true };

        var known = width > 0 && height > 0;
        return item with
        {
            Indexed = true,
            Width = known ? width : null,
            Height = known ? height : null,
            Duration = duration > 0 ? duration : null,
        };
    }
}
