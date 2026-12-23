using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// The folder tree's route: a folder's sub-folders, page by page (agents/docs/features/folder-tree.md).
/// </summary>
internal static class FolderTreeEndpoints
{
    /// <summary>Sub-folders in a page when the request doesn't say.</summary>
    internal const int DefaultLimit = 200;

    private static readonly string GetSubFoldersDescription = $"""
        Only the folders of `path`, in name order (numbers by value, case aside), {DefaultLimit} at a time unless
        `limit` says (at most {LibraryBrowser.MaxSubFolderPage}). Pages follow each other by passing the previous
        page's `next` as `after`; `total` counts every sub-folder the caller sees.
        `hasChildren` tells whether a folder holds folders of its own. It is read from the folder's first
        {LibraryBrowser.PeekEntries} entries, else from the index; null when neither tells (show it as one that may
        open). Hidden items follow the server's setting, and SFE's work folder is never listed.
        """;

    /// <summary>Maps <c>GET api/browse/folders</c>.</summary>
    internal static void MapFolderTree(RouteGroupBuilder api) =>
        api.MapGet("/browse/folders", SubFoldersAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped(
                "404 for a folder the subject doesn't see; hidden folders left out, a folder only on the way to "
                    + "others lists the way only"
            )
            .WithName("GetSubFolders")
            .WithTags("Library")
            .WithSummary("The folders of a folder, for the folder tree.")
            .WithDescription(GetSubFoldersDescription);

    private static async Task<Results<Ok<SubFolderPage>, NotFound>> SubFoldersAsync(
        [AsParameters] LibraryRequest library,
        [AsParameters] SubFolderQuery query,
        IndexedSubFolders index,
        CancellationToken cancellationToken
    )
    {
        var (browser, paths, current, _, _, loggerFactory, _) = library;
        var (path, after, limit) = query;
        var state = await current.GetAsync();
        if (BrowseEndpoints.FolderListing(state, paths, path) is not { } folder)
            return TypedResults.NotFound();

        // What a sub-folder's own listing leaves out, from the rules alone (no look at the disk per sub-folder).
        Func<string, ListingFilter?>? filterOf = state.Access.FolderPolicy.IsUnrestricted
            ? null
            : child => state.ListingFilterOf(child, state.Access.At(child));
        var ask = new SubFolderAsk(
            path,
            string.IsNullOrEmpty(after) ? null : after,
            limit ?? DefaultLimit,
            folder.Filter,
            filterOf
        );
        if (browser.SubFolders(ask) is not { } page)
            return TypedResults.NotFound();
        var logger = loggerFactory.CreateLogger(typeof(FolderTreeEndpoints));
        return TypedResults.Ok(await AskIndexAsync(page, index, paths, logger, cancellationToken));
    }

    /// <summary>
    /// The page with what the index knows of the folders a look at the disk didn't tell; as it was when the index
    /// can't be read (logged): the tree works without it.
    /// </summary>
    private static async Task<SubFolderPage> AskIndexAsync(
        SubFolderPage page,
        IndexedSubFolders index,
        LibraryPaths paths,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        var unknown = new Dictionary<string, string>(LibraryPaths.PathComparer);
        foreach (var item in page.Items.Where(i => i.HasChildren is null))
        {
            if (paths.TryResolve(item.Path, out var full))
                unknown[full] = item.Path;
        }
        if (unknown.Count == 0)
            return page;
        try
        {
            var known = await index.HoldFoldersAsync(unknown.Keys, cancellationToken);
            var byPath = new Dictionary<string, bool>(LibraryPaths.PathComparer);
            foreach (var (full, holds) in known)
            {
                if (unknown.TryGetValue(full, out var relative))
                    byPath[relative] = holds;
            }
            return page with
            {
                Items =
                [
                    .. page.Items.Select(i => byPath.TryGetValue(i.Path, out var h) ? i with { HasChildren = h } : i),
                ],
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot read from the index which folders of {Path} hold folders", page.Path);
            return page;
        }
    }
}
