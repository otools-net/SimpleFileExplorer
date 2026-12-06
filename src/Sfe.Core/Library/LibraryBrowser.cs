using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Files.Writing;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>Lists folders straight from disk.</summary>
public sealed partial class LibraryBrowser(
    LibraryPaths paths,
    MediaClassifier classifier,
    IOptionsMonitor<SfeOptions> options,
    ItemsBeingWritten writing,
    ILogger<LibraryBrowser> logger
)
{
    /// <summary>The files and folders being written in the library, and how far each is (for listings).</summary>
    public ItemsBeingWritten Writing => writing;

    private static readonly EnumerationOptions WithHidden = CreateEnumerationOptions(showHidden: true);
    private static readonly EnumerationOptions WithoutHidden = CreateEnumerationOptions(showHidden: false);

    /// <summary>How folders are listed and scanned; follows the "show hidden items" setting.</summary>
    public EnumerationOptions EnumerationOptions => options.CurrentValue.ShowHiddenItems ? WithHidden : WithoutHidden;

    /// <summary>Sorted listings kept for the next pages of a folder (most recently used last).</summary>
    private const int CachedListings = 8;

    private readonly Lock _cacheGate = new();
    private readonly List<CachedListing> _cache = [];

    private sealed record ListingKey(string FullPath, SortField Sort, bool Descending, bool ShowHidden);

    /// <param name="Key">The folder and the order it was listed in.</param>
    /// <param name="Version">Last write time of the folder: it changes when an entry is added, removed or
    /// renamed.</param>
    /// <param name="Items">The folder's entries, sorted.</param>
    /// <param name="DirectoryCount">How many of them are folders.</param>
    private sealed record CachedListing(ListingKey Key, DateTime Version, List<LibraryItem> Items, int DirectoryCount)
    {
        private Dictionary<string, int>? _positions;

        /// <summary>
        /// Where each name is in <see cref="Items"/>: built once, for the listings that folder rules filter.
        /// </summary>
        public Dictionary<string, int> Positions =>
            _positions ??= Items
                .Select((item, index) => (item.Name, index))
                .DistinctBy(e => e.Name, LibraryPaths.PathComparer)
                .ToDictionary(e => e.Name, e => e.index, LibraryPaths.PathComparer);
    }

    /// <param name="relativePath">The folder, relative to the library root; null or empty for the root.</param>
    /// <param name="offset">How many entries the page skips.</param>
    /// <param name="limit">How many entries it holds at most.</param>
    /// <param name="order">The sort; by name when null.</param>
    /// <param name="filter">What folder rules leave out; offsets and counts are those of what is left.</param>
    /// <returns>null when the folder does not exist or is outside the library.</returns>
    /// <remarks>
    /// The first page (offset 0) lists the folder from disk. The next pages reuse that sorted listing while the
    /// folder is unchanged: scrolling through a folder of a hundred thousand entries lists and sorts it once instead
    /// of once per page. Sizes and dates on later pages are those read for the first page. A filter costs what it
    /// names (the few entries folder rules are about), not the size of the folder.
    /// </remarks>
    public DirectoryListing? List(
        string? relativePath,
        int offset,
        int limit,
        ListingOrder? order = null,
        ListingFilter? filter = null
    )
    {
        var (sort, descending) = order ?? ListingOrder.Default;
        if (!paths.TryResolve(relativePath, out var fullPath))
            return null;

        var directory = new DirectoryInfo(fullPath);
        if (!directory.Exists)
            return null;

        var listing = GetListing(directory, sort, descending, reuse: offset > 0);

        var path = paths.ToRelative(directory.FullName) ?? string.Empty;
        var (items, total, directories) = filter is null
            ? (listing.Items.Skip(offset).Take(limit).ToList(), listing.Items.Count, listing.DirectoryCount)
            : Filtered(listing, filter, offset, limit);

        return new DirectoryListing(
            Path: path,
            Name: path.Length == 0 ? paths.RootName : directory.Name,
            ParentPath: path.Length == 0 ? null : ParentOf(path),
            Breadcrumbs: BuildBreadcrumbs(path),
            Items: items,
            Offset: offset,
            Limit: limit,
            Total: total,
            DirectoryCount: directories,
            FileCount: total - directories
        );
    }

    /// <summary>
    /// A page of the listing without what <paramref name="filter"/> leaves out, with the counts of what is left.
    /// </summary>
    private static (List<LibraryItem> Items, int Total, int Directories) Filtered(
        CachedListing listing,
        ListingFilter filter,
        int offset,
        int limit
    )
    {
        var entries = listing.Items;
        var positions = listing.Positions;
        if (filter.Only is { } only)
        {
            var shown = only.Where(name => !filter.Hidden.Contains(name))
                .Select(name => positions.TryGetValue(name, out var index) ? index : -1)
                .Where(index => index >= 0)
                .Distinct()
                .Order()
                .Select(index => entries[index])
                .ToList();
            return (
                shown.Skip(offset).Take(limit).ToList(),
                shown.Count,
                shown.Count(i => i.Kind == ItemKind.Directory)
            );
        }

        var hidden = filter
            .Hidden.Select(name => positions.TryGetValue(name, out var index) ? index : -1)
            .Where(index => index >= 0)
            .ToHashSet();
        var sorted = hidden.Order().ToList();
        // The entry at `offset` once the hidden ones are left out: each hidden one up to it moves it one further.
        var raw = offset;
        foreach (var index in sorted)
        {
            if (index > raw)
                break;
            raw++;
        }

        var page = new List<LibraryItem>(Math.Min(limit, Math.Max(0, entries.Count - raw)));
        for (; raw < entries.Count && page.Count < limit; raw++)
        {
            if (!hidden.Contains(raw))
                page.Add(entries[raw]);
        }
        return (
            page,
            entries.Count - hidden.Count,
            listing.DirectoryCount - sorted.Count(index => index < listing.DirectoryCount)
        );
    }

    /// <summary>
    /// A folder (root-relative) was changed through SFE: file management, uploads, the trash (agents/docs/features/
    /// change-feed.md). Raised synchronously by <see cref="Invalidate"/>, in the request or job that changed it.
    /// </summary>
    public event Action<string>? FolderChanged;

    private long _changes;

    /// <summary>
    /// How many times SFE changed a folder of the library since the start (<see cref="Invalidate"/>): a figure that
    /// moves when space may have been taken or freed (the storage bar's cache, agents/docs/features/storage-usage.md).
    /// </summary>
    public long Changes => Interlocked.Read(ref _changes);

    /// <summary>
    /// Forgets what is kept of the folder <paramref name="fullPath"/> (its sorted listings, its cover, its
    /// sub-folders), after SFE changed it: its last write time, which tells a change otherwise, is not reliable
    /// everywhere (FAT keeps it to 2 seconds, some network shares don't update it).
    /// </summary>
    public void Invalidate(string fullPath)
    {
        Interlocked.Increment(ref _changes);
        // After the listing is forgotten: whoever listens lists it anew.
        if (Forget(fullPath) is { } changed && FolderChanged is { } handlers)
        {
            // A listener failing (a connection gone) must not fail the operation that changed the folder.
            foreach (var handler in handlers.GetInvocationList().Cast<Action<string>>())
                TryTell(handler, changed);
        }
    }

    /// <summary>
    /// One listener told of a folder changed; what it throws is logged, and the others are still told.
    /// </summary>
    private void TryTell(Action<string> handler, string folder)
    {
        try
        {
            handler(folder);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogWarning(ex, "A part of SFE failed when it learned that the folder {Folder} changed", folder);
        }
    }

    /// <summary>
    /// Forgets what is kept of the folder <paramref name="fullPath"/> without raising <see cref="FolderChanged"/>: a
    /// change made outside SFE, which <see cref="Watching.FolderWatchers"/> tells. Returns the folder root-relative
    /// (null outside the library).
    /// </summary>
    public string? Forget(string fullPath)
    {
        var folder = Path.TrimEndingDirectorySeparator(fullPath);
        lock (_cacheGate)
        {
            _cache.RemoveAll(c =>
                LibraryPaths.PathComparer.Equals(Path.TrimEndingDirectorySeparator(c.Key.FullPath), folder)
            );
        }
        ForgetFolderNames(folder);

        lock (_coversGate)
        {
            foreach (
                var key in _covers
                    .Keys.Where(k =>
                        LibraryPaths.PathComparer.Equals(Path.TrimEndingDirectorySeparator(k.FullPath), folder)
                    )
                    .ToList()
            )
            {
                _covers.Remove(key);
            }
        }
        return paths.ToRelative(folder);
    }

    /// <param name="directory">The folder.</param>
    /// <param name="sort">What the entries are sorted by.</param>
    /// <param name="descending">Whether the order is reversed.</param>
    /// <param name="reuse">Take the cached listing when the folder is unchanged; false lists it from disk anew.</param>
    private CachedListing GetListing(DirectoryInfo directory, SortField sort, bool descending, bool reuse)
    {
        var key = new ListingKey(directory.FullName, sort, descending, options.CurrentValue.ShowHiddenItems);
        var version = directory.LastWriteTimeUtc;
        var listing = reuse ? FindCached(key, version) : null;
        if (listing is null)
        {
            var items = Sort(
                    directory.EnumerateFileSystemInfos("*", EnumerationOptions).Select(ToItem).OfType<LibraryItem>(),
                    sort,
                    descending
                )
                .ToList();
            listing = new CachedListing(key, version, items, items.Count(e => e.Kind == ItemKind.Directory));
            Store(listing);
        }

        return listing;
    }

    private CachedListing? FindCached(ListingKey key, DateTime version)
    {
        lock (_cacheGate)
        {
            var index = _cache.FindIndex(c => c.Key == key);
            if (index < 0)
                return null;

            var cached = _cache[index];
            _cache.RemoveAt(index);
            if (cached.Version != version)
                return null;
            _cache.Add(cached);
            return cached;
        }
    }

    private void Store(CachedListing listing)
    {
        lock (_cacheGate)
        {
            _cache.RemoveAll(c => c.Key == listing.Key);
            _cache.Add(listing);
            if (_cache.Count > CachedListings)
                _cache.RemoveAt(0);
        }
    }

    /// <returns>null outside the library, and for SFE's work folder at its root (never listed, hidden items or
    /// not).</returns>
    public LibraryItem? ToItem(FileSystemInfo info)
    {
        var path = paths.ToRelative(info.FullName);
        if (path is null || LibraryPaths.IsWorkFolderRelative(path))
            return null;

        return info switch
        {
            DirectoryInfo => new LibraryItem(info.Name, path, ItemKind.Directory, null, null, info.LastWriteTimeUtc),
            FileInfo file => new LibraryItem(
                file.Name,
                path,
                classifier.Classify(file.Extension),
                NormalizeExtension(file.Extension),
                file.Length,
                file.LastWriteTimeUtc,
                ReadOnly: file.IsReadOnly ? true : null
            ),
            _ => null,
        };
    }

    /// <summary>
    /// The way from the library root to <paramref name="relativePath"/>: the root first, then each folder down to
    /// it.
    /// </summary>
    public IReadOnlyList<Breadcrumb> BuildBreadcrumbs(string relativePath)
    {
        var crumbs = new List<Breadcrumb> { new(paths.RootName, string.Empty) };
        var current = string.Empty;
        foreach (var segment in relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            current = current.Length == 0 ? segment : current + "/" + segment;
            crumbs.Add(new Breadcrumb(segment, current));
        }

        return crumbs;
    }

    /// <summary>An extension as listings show it: lower case, without its dot; null when there is none.</summary>
    public static string? NormalizeExtension(string? extension) =>
        string.IsNullOrEmpty(extension) ? null : extension.TrimStart('.').ToLowerInvariant();

    private static string ParentOf(string relativePath)
    {
        var index = relativePath.LastIndexOf('/');
        return index < 0 ? string.Empty : relativePath[..index];
    }

    private static IEnumerable<LibraryItem> Sort(IEnumerable<LibraryItem> items, SortField sort, bool descending)
    {
        // Folders always come first, whatever the sort.
        var ordered = items.OrderBy(i => i.Kind == ItemKind.Directory ? 0 : 1);
        return (sort, descending) switch
        {
            (SortField.Modified, false) => ordered
                .ThenBy(i => i.Modified)
                .ThenBy(i => i.Name, NaturalComparer.Instance),
            (SortField.Modified, true) => ordered
                .ThenByDescending(i => i.Modified)
                .ThenBy(i => i.Name, NaturalComparer.Instance),
            (SortField.Size, false) => ordered.ThenBy(i => i.Size).ThenBy(i => i.Name, NaturalComparer.Instance),
            (SortField.Size, true) => ordered
                .ThenByDescending(i => i.Size)
                .ThenBy(i => i.Name, NaturalComparer.Instance),
            (SortField.Type, false) => ordered.ThenBy(i => i.Extension).ThenBy(i => i.Name, NaturalComparer.Instance),
            (SortField.Type, true) => ordered
                .ThenByDescending(i => i.Extension)
                .ThenBy(i => i.Name, NaturalComparer.Instance),
            (_, false) => ordered.ThenBy(i => i.Name, NaturalComparer.Instance),
            (_, true) => ordered.ThenByDescending(i => i.Name, NaturalComparer.Instance),
        };
    }

    private static EnumerationOptions CreateEnumerationOptions(bool showHidden) =>
        new()
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = showHidden ? 0 : FileAttributes.Hidden | FileAttributes.System,
        };
}
