using System.IO.Enumeration;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>
/// A folder's sub-folders page by page, for the folder tree (agents/docs/features/folder-tree.md): the names read once
/// and kept while the folder is unchanged, pages found by name (keyset), and for each folder of a page whether it
/// holds folders, from a look at its first entries.
/// </summary>
public sealed partial class LibraryBrowser
{
    /// <summary>Most sub-folders one page holds.</summary>
    public const int MaxSubFolderPage = 500;

    /// <summary>
    /// Entries read at most in a folder to tell whether it holds folders: a folder of a hundred thousand files is not
    /// read in full for an arrow. Past it, the answer is unknown (the index may know).
    /// </summary>
    public const int PeekEntries = 64;

    /// <summary>Entries read at most for one page: the folders after it are told as unknown.</summary>
    public const int PeekBudget = 4096;

    /// <summary>Folders whose sub-folders are kept (most recently used last).</summary>
    private const int CachedFolderLists = 32;

    private readonly Lock _folderListsGate = new();
    private readonly List<FolderNames> _folderLists = [];

    /// <summary>
    /// The page of the folder <see cref="SubFolderAsk.Path"/>'s sub-folders after <see cref="SubFolderAsk.After"/>,
    /// in name order (numbers by value, case aside, then ordinal: two names never tie).
    /// </summary>
    /// <returns>null when the folder does not exist or is outside the library.</returns>
    /// <remarks>
    /// Costs a binary search and the page while the folder is unchanged, plus at most <see cref="PeekEntries"/>
    /// entries read per folder of the page and <see cref="PeekBudget"/> for the whole page.
    /// </remarks>
    public SubFolderPage? SubFolders(SubFolderAsk ask)
    {
        if (!paths.TryResolve(ask.Path, out var fullPath))
            return null;
        var directory = new DirectoryInfo(fullPath);
        if (!directory.Exists)
            return null;

        var path = paths.ToRelative(directory.FullName) ?? string.Empty;
        var names = GetFolderNames(directory, root: path.Length == 0);
        var (page, total, more) = names.Page(ask.Filter, ask.After, Math.Clamp(ask.Limit, 1, MaxSubFolderPage));
        var budget = PeekBudget;
        var items = new List<SubFolder>(page.Count);
        foreach (var name in page)
        {
            var child = path.Length == 0 ? name : path + "/" + name;
            var filter = ask.FilterOf?.Invoke(child);
            var holds = HoldsFolders(Path.Combine(directory.FullName, name), filter, ref budget);
            items.Add(new SubFolder(name, child, holds));
        }
        return new SubFolderPage(path, items, total, more && page.Count > 0 ? page[^1] : null);
    }

    /// <summary>
    /// Whether the folder <paramref name="fullPath"/> holds a folder that <paramref name="filter"/> shows, from its
    /// first <see cref="PeekEntries"/> entries; null when they didn't tell, or <paramref name="budget"/> ran out.
    /// </summary>
    private bool? HoldsFolders(string fullPath, ListingFilter? filter, ref int budget)
    {
        if (budget <= 0)
            return null;
        try
        {
            var entries = new FileSystemEnumerable<string?>(
                fullPath,
                (ref entry) => entry.IsDirectory ? entry.FileName.ToString() : null,
                EnumerationOptions
            );
            var read = 0;
            foreach (var name in entries)
            {
                if (read++ >= PeekEntries || budget-- <= 0)
                    return null;
                if (name is not null && (filter is null || filter.Shows(name)))
                    return true;
            }
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Gone since the listing, or closed to the server: nothing to open.
            return false;
        }
    }

    /// <summary>The names of the folders in <paramref name="directory"/>, sorted; kept while it is unchanged.</summary>
    /// <param name="directory">The folder.</param>
    /// <param name="root">It is the library root: SFE's work folder is left out.</param>
    private FolderNames GetFolderNames(DirectoryInfo directory, bool root)
    {
        var showHidden = options.CurrentValue.ShowHiddenItems;
        var version = directory.LastWriteTimeUtc;
        bool Same(FolderNames c) => c.ShowHidden == showHidden && c.FullPath == directory.FullName;
        lock (_folderListsGate)
        {
            var index = _folderLists.FindIndex(Same);
            if (index >= 0)
            {
                var cached = _folderLists[index];
                _folderLists.RemoveAt(index);
                if (cached.Version == version)
                {
                    _folderLists.Add(cached);
                    return cached;
                }
            }
        }

        var names = new FileSystemEnumerable<string>(
            directory.FullName,
            (ref entry) => entry.FileName.ToString(),
            EnumerationOptions
        )
        {
            ShouldIncludePredicate = (ref entry) => entry.IsDirectory,
        }
            .Where(name => !root || !LibraryPaths.IsWorkFolderRelative(name))
            .ToArray();
        Array.Sort(names, FolderNames.Order);
        var list = new FolderNames(directory.FullName, showHidden, version, names);
        lock (_folderListsGate)
        {
            _folderLists.RemoveAll(Same);
            _folderLists.Add(list);
            if (_folderLists.Count > CachedFolderLists)
                _folderLists.RemoveAt(0);
        }
        return list;
    }

    /// <summary>Forgets the sub-folders kept of the folder <paramref name="folder"/> (full path, trimmed).</summary>
    private void ForgetFolderNames(string folder)
    {
        lock (_folderListsGate)
        {
            _folderLists.RemoveAll(c =>
                LibraryPaths.PathComparer.Equals(Path.TrimEndingDirectorySeparator(c.FullPath), folder)
            );
        }
    }
}
