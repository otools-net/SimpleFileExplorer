using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// The pages guests list in a public share: a folder from its owner's sorted snapshot (<see cref="LibraryBrowser"/>,
/// the owner's folder rules as a listing filter, sub-folders left out unless the share shows them), or the items of a
/// share of items by position. Nothing proportional to a folder's size per page beyond what browsing already costs.
/// </summary>
internal static class SharedListings
{
    /// <summary>The most entries of a page.</summary>
    public const int PageSize = 200;

    /// <summary>
    /// The page starting at <paramref name="from"/> of the place <paramref name="path"/> names (a folder's entries,
    /// or a file alone; for a share of items with no path, its items); null when the share doesn't give it.
    /// </summary>
    public static SharedItemPage? Page(SharedScope scope, string? path, int from)
    {
        from = Math.Max(0, from);
        if (scope.Share.Kind == Core.Data.PublicShareKind.Items && string.IsNullOrEmpty(path?.Trim('/')))
            return ItemsPage(scope, from);
        if (scope.Resolve(path) is not { } place)
            return null;
        if (!place.IsFolder)
            return ItemOf(scope, place) is { } file ? new SharedItemPage([file], 1, null) : null;
        return FolderPage(scope, place, from);
    }

    /// <summary>The share's file, folder or item at <paramref name="place"/> as guests see it.</summary>
    public static SharedItem? ItemOf(SharedScope scope, SharedPlace place)
    {
        FileSystemInfo info = place.IsFolder ? new DirectoryInfo(place.FullPath) : new FileInfo(place.FullPath);
        return Browser(scope).ToItem(info) is { } item ? Guest(item, place.Shown) : null;
    }

    /// <summary>A page of the share's items, by position; items gone or no longer shared are left out.</summary>
    private static SharedItemPage ItemsPage(SharedScope scope, int from)
    {
        var items = scope.Share.Items;
        var page = new List<SharedItem>();
        int? next = null;
        foreach (var item in items.Where(i => i.Position >= from))
        {
            if (page.Count == PageSize)
            {
                next = item.Position;
                break;
            }
            if (scope.Item(item) is { } place && ItemOf(scope, place) is { } shown)
                page.Add(shown);
        }
        return new SharedItemPage(page, items.Count, next);
    }

    /// <summary>A page of a folder of the share, as its owner lists it now.</summary>
    private static SharedItemPage? FolderPage(SharedScope scope, SharedPlace place, int from)
    {
        var browser = Browser(scope);
        var owner = scope.Owner;
        if (owner.At(scope.Paths, place.Relative) is not { IsVisible: true } access)
            return null;
        var filter = owner.ListingFilterOf(place.Relative, access);
        var listing = browser.List(place.Relative, from, PageSize, filter: filter);
        if (listing is null)
            return null;

        if (!scope.Share.ShowSubfolders && listing.DirectoryCount > 0)
        {
            // Folders come first: the files start after them (the second call reuses the snapshot of the first).
            listing = browser.List(place.Relative, listing.DirectoryCount + from, PageSize, filter: filter);
            if (listing is null)
                return null;
        }

        var total = scope.Share.ShowSubfolders ? listing.Total : listing.FileCount;
        var items = listing
            .Items.Where(item => scope.Share.ShowSubfolders || item.Kind != ItemKind.Directory)
            .Select(item => Guest(item, Join(place.Shown, item.Name)))
            .ToList();
        var end = from + items.Count;
        return new SharedItemPage(items, total, end < total && items.Count > 0 ? end : null);
    }

    private static SharedItem Guest(LibraryItem item, string path) =>
        new(
            item.Name,
            path,
            item.Kind,
            item.Extension,
            item.Kind == ItemKind.Directory ? null : item.Size,
            item.Modified
        );

    private static string Join(string folder, string name) => folder.Length == 0 ? name : folder + "/" + name;

    private static LibraryBrowser Browser(SharedScope scope) => scope.Library.GetRequiredService<LibraryBrowser>();
}
