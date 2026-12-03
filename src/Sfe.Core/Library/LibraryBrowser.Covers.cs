using Otools.Net.Sfe.Core.Options.Browsing;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>The pictures shown on folder cards, read from each folder and kept a while.</summary>
public sealed partial class LibraryBrowser
{
    /// <summary>Most pictures a folder card can show (<see cref="BrowseOptions.FolderPictures"/>).</summary>
    public const int MaxFolderPictures = 16;

    /// <summary>Folders one <see cref="Covers"/> call may name.</summary>
    public const int MaxCoverPaths = 100;

    /// <summary>
    /// Entries read at most to find a folder's cover: a folder of a hundred thousand files is not read in full for
    /// four pictures. NTFS lists in name order, so there the cover is the same; elsewhere it comes from the first ones.
    /// </summary>
    private const int MaxCoverEntries = 5000;

    /// <summary>Covers kept; all are dropped when full (each costs one folder read to rebuild).</summary>
    private const int CachedCovers = 4096;

    private readonly Lock _coversGate = new();

    private readonly Dictionary<CoverKey, CachedCover> _covers = [];

    private sealed record CoverKey(string FullPath, bool ShowHidden, bool Videos, int Count);

    private sealed record CachedCover(DateTime Version, IReadOnlyList<LibraryItem> Items);

    /// <summary>
    /// The first <see cref="BrowseOptions.FolderPictures"/> pictures (images, and videos when
    /// <paramref name="videos"/>) of each folder, in name order, for the folder cards of a listing. Only the folder's
    /// own files count, not its sub-folders. Empty lists when the setting is 0.
    /// </summary>
    /// <param name="relativePaths">The folders, relative to the library root.</param>
    /// <param name="videos">Include videos: only worth it when they have thumbnails.</param>
    /// <returns>One cover per existing folder of the library; the others are left out.</returns>
    /// <remarks>
    /// Kept while the folder is unchanged (its last write time changes when an entry is added or removed).
    /// </remarks>
    public IReadOnlyList<FolderCover> Covers(IEnumerable<string> relativePaths, bool videos)
    {
        var showHidden = options.CurrentValue.ShowHiddenItems;
        var count = Math.Clamp(options.CurrentValue.Browse.FolderPictures, 0, MaxFolderPictures);
        var covers = new List<FolderCover>();
        foreach (var relativePath in relativePaths)
        {
            if (!paths.TryResolve(relativePath, out var fullPath))
                continue;

            var directory = new DirectoryInfo(fullPath);
            if (!directory.Exists || paths.ToRelative(directory.FullName) is not { } path)
                continue;

            var key = new CoverKey(directory.FullName, showHidden, videos, count);
            var version = directory.LastWriteTimeUtc;
            CachedCover? cached;
            lock (_coversGate)
                _covers.TryGetValue(key, out cached);

            if (cached is null || cached.Version != version)
            {
                cached = new CachedCover(version, ReadCover(directory, videos, count));
                lock (_coversGate)
                {
                    if (_covers.Count >= CachedCovers)
                        _covers.Clear();
                    _covers[key] = cached;
                }
            }

            covers.Add(new FolderCover(path, cached.Items));
        }

        return covers;
    }

    private List<LibraryItem> ReadCover(DirectoryInfo directory, bool videos, int count)
    {
        // The smallest names so far, in order: a short insertion sort instead of sorting the whole folder.
        var cover = new List<LibraryItem>(count + 1);
        if (count == 0)
            return cover;

        try
        {
            foreach (var file in directory.EnumerateFiles("*", EnumerationOptions).Take(MaxCoverEntries))
            {
                var kind = classifier.Classify(file.Extension);
                if (kind is not (ItemKind.Image or ItemKind.Video) || (kind == ItemKind.Video && !videos))
                    continue;
                if (cover.Count == count && NaturalComparer.Instance.Compare(file.Name, cover[^1].Name) >= 0)
                    continue;
                if (ToItem(file) is not { } item)
                    continue;

                var index = cover.FindIndex(c => NaturalComparer.Instance.Compare(item.Name, c.Name) < 0);
                cover.Insert(index < 0 ? cover.Count : index, item);
                if (cover.Count > count)
                    cover.RemoveAt(count);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Unreadable or removed meanwhile: a card without pictures.
        }

        return cover;
    }
}
