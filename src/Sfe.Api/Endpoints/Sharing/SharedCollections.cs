using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Collections;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What guests read of a link to a collection (A3.3, agents/docs/features/collections.md): its files in the
/// collection's order as they are now, those that the link's owner sees by the folder rules (in the database) and may
/// still view and share (each file of a page checked again, as every place of a share). A page reads at most
/// <see cref="SharedListings.PageSize"/> rows; a zip reads the collection whole, which its cap bounds.
/// </summary>
internal static class SharedCollections
{
    /// <summary>
    /// The page after <paramref name="after"/> (empty: the first) of the collection's files, with their count; null
    /// when the cursor isn't one.
    /// </summary>
    public static async Task<SharedItemPage?> PageAsync(
        SharedScope scope,
        string? after,
        CancellationToken cancellationToken
    )
    {
        var collection = scope.Collection!;
        var visible = scope.Owner.Visible();
        var files = scope.Library.GetRequiredService<CollectionFiles>();
        var page = await files.PageAsync(collection.Id, visible, after, SharedListings.PageSize, cancellationToken);
        if (page is null)
            return null;
        var items = page
            .Files.Select(scope.CollectionPlace)
            .OfType<SharedPlace>()
            .Select(place => SharedListings.ItemOf(scope, place))
            .OfType<SharedItem>()
            .ToList();
        return new SharedItemPage(items, await CountAsync(scope, cancellationToken), null, page.Next);
    }

    /// <summary>How many of the collection's files its owner sees now (by the folder rules).</summary>
    public static Task<int> CountAsync(SharedScope scope, CancellationToken cancellationToken) =>
        scope
            .Library.GetRequiredService<CollectionReader>()
            .CountAsync(scope.Collection!.Id, scope.Owner.Visible(), cancellationToken);

    /// <summary>
    /// Every file of the collection that guests may download now, for a zip of it: those that the owner may still
    /// view, share and download (the others are left out, not refused).
    /// </summary>
    public static async Task<List<SharedPlace>> DownloadablePlacesAsync(
        SharedScope scope,
        CancellationToken cancellationToken
    )
    {
        var files = scope.Library.GetRequiredService<CollectionFiles>();
        var all = await files.AllAsync(scope.Collection!.Id, scope.Owner.Visible(), cancellationToken);
        return [.. all.Select(scope.CollectionPlace).OfType<SharedPlace>().Where(scope.MayDownload)];
    }
}
