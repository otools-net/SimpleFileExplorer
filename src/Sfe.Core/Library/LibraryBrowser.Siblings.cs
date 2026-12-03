using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>The folders before and after a folder in its parent, for the previous and next folder buttons.</summary>
public sealed partial class LibraryBrowser
{
    /// <summary>The folders before and after a folder in its parent, listed with the given sort.</summary>
    /// <param name="relativePath">The folder, relative to the library root.</param>
    /// <param name="sort">What the parent's folders are sorted by.</param>
    /// <param name="descending">Whether the order is reversed.</param>
    /// <param name="filter">What folder rules leave out of the parent's listing.</param>
    /// <returns>null when the folder does not exist or is outside the library; no siblings for the root.</returns>
    /// <remarks>
    /// Reuses the parent's sorted listing while the parent is unchanged: stepping folder after folder through a parent
    /// of many sub-folders lists it once.
    /// </remarks>
    public FolderSiblings? Siblings(
        string? relativePath,
        SortField sort = SortField.Name,
        bool descending = false,
        ListingFilter? filter = null
    )
    {
        if (!paths.TryResolve(relativePath, out var fullPath))
            return null;

        var directory = new DirectoryInfo(fullPath);
        if (!directory.Exists)
            return null;

        var path = paths.ToRelative(directory.FullName) ?? string.Empty;
        if (path.Length == 0 || directory.Parent is not { } parent)
            return new FolderSiblings(path, null, null, 0, 0);

        var listing = GetListing(parent, sort, descending, reuse: true);
        // Folders come first in a listing.
        var folders = listing
            .Items.Take(listing.DirectoryCount)
            .Where(i => filter is null || filter.Shows(i.Name))
            .ToList();
        var index = folders.FindIndex(i => string.Equals(i.Path, path, LibraryPaths.PathComparison));
        if (index < 0)
            return new FolderSiblings(path, null, null, 0, folders.Count); // hidden, or created since the listing

        return new FolderSiblings(
            Path: path,
            Previous: index > 0 ? folders[index - 1] : null,
            Next: index < folders.Count - 1 ? folders[index + 1] : null,
            Position: index + 1,
            Count: folders.Count
        );
    }
}
