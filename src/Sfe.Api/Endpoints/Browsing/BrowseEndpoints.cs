using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Options.Browsing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// Folders browsed and the library searched (routes of <see cref="LibraryEndpoints"/>).
/// </summary>
internal static class BrowseEndpoints
{
    private const string BrowseDescription = """
        `nameFilter` keeps only the items whose name (extension included) contains that text, ignoring case and
        accents; it is taken as typed (no wildcards nor search terms) and is at most 255 characters long. Offsets,
        `total` and the counts are then those of the items kept, so the next pages pass the same `nameFilter`.
        """;

    private const string GetFolderSiblingsDescription = """
        Pass the `sort` and `desc` the parent is listed with (as for `/browse`): the siblings follow that order.
        The library root has no siblings.
        """;

    private static readonly string GetFolderCoversDescription = $"""
        Takes up to {LibraryBrowser.MaxCoverPaths} folders and returns, for each one that exists, its first
        `Browse:FolderPictures` images and videos in name order (videos only when thumbnails are available).
        Only a folder's own files count; a folder without any, or a setting of 0, gets an empty list.
        """;

    private const string SearchDescription = """
        `,` separates alternatives (OR), a space separates required terms (AND), `-term` excludes,
        `s:<10mb` / `s:>=1gb` / `s:700mb` filter by size, `e:mp4` by extension, `w:>=1920` / `h:<720` /
        `r:1920x1080` by resolution, `d:>10m` by duration, `type:image` / `type:video` / `type:audio` /
        `type:other` by kind of file, a leading `*` matches the whole path instead of the file name, `t:name`
        (or `tag:"two words"`) finds files with a tag or any tag inheriting from it, and `special:untagged`
        files without tags. `fav:yes` finds the signed-in account's favourites (a visitor has none), `rating:4` /
        `rating:>=4` / `rating:none` the files by their rating, the same for everyone. `health:temp` finds
        temporary and junk files by their names, `health:broken` pictures, videos and audio files a scan couldn't read, `health:badext` files whose
        content doesn't match their extension and `health:name` names other systems refuse (the last two as scans
        found them). A `-` before any term (`-e:mp4`, `-s:>1gb`, `-w:1920`,
        `-t:name`, `-fav:yes`) finds the files that term doesn't. Files with a hidden tag (Archived) are left out
        unless the search names that tag.

        `sort` is `path` (default, grouped by folder), `name`, `modified`, `size`, `type`, `duration`,
        `resolution` (width × height), `rating` or `taken` (date taken); `desc` reverses it. The last four list the
        files whose value is known first, then the others by path, in both directions.
        `picturesAndVideos=true` keeps only the pictures and videos among the matches (what the timeline lists).
        Pages follow each other by passing the previous page's `next` as `after`, with the same sort.
        The first page also gives `total`, the number of matches counted up to 10,000 (`totalCapped` when there
        are more); the next pages leave it null.
        """;

    /// <summary>Folders browsed and the library searched.</summary>
    internal static void MapBrowse(RouteGroupBuilder api)
    {
        api.MapGet("/browse", BrowseAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped(
                "404 for a folder the subject doesn't see; hidden entries left out of the listing and its counts"
            )
            .WithName("Browse")
            .WithTags("Library")
            .WithSummary("Lists a folder of the library (folders first).")
            .WithDescription(BrowseDescription);

        api.MapGet("/browse/siblings", SiblingsAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("404 for a folder the subject doesn't see; hidden siblings skipped")
            .WithName("GetFolderSiblings")
            .WithTags("Library")
            .WithSummary("The folders before and after a folder in its parent.")
            .WithDescription(GetFolderSiblingsDescription);

        api.MapPost("/browse/covers", CoversAsync)
            .RequireRateLimiting(RequestLimits.Media)
            .RequireRight(Rights.Browse)
            .FolderScoped("folders the subject doesn't browse get no cover; hidden pictures left out")
            .WithName("GetFolderCovers")
            .WithTags("Library")
            .WithSummary("The first pictures of folders, shown on their cards.")
            .WithDescription(GetFolderCoversDescription);

        api.MapGet("/search", SearchAsync)
            .RequireRateLimiting(RequestLimits.Search)
            .RequireRight(Rights.Browse)
            .FolderScoped("404 for a scope the subject doesn't see; only the files it sees are searched")
            .WithName("Search")
            .WithTags("Library")
            .WithSummary("Searches the file index.")
            .WithDescription(SearchDescription);
    }

    private static async Task<Results<Ok<DirectoryListing>, NotFound, ProblemHttpResult>> BrowseAsync(
        [AsParameters] BrowseIndex index,
        [AsParameters] LibraryRequest library,
        [AsParameters] BrowseQuery query,
        WorkFolder workFolder,
        FolderOrderService folderOrders,
        CancellationToken cancellationToken
    )
    {
        var (_, _, indexing, marks) = index;
        var (browser, paths, current, _, options, loggerFactory, _) = library;
        var (path, offset, _, _, _, _, nameFilter) = query;
        if (nameFilter?.Length > NameFilter.MaxLength)
            return NameFilterTooLong();
        var state = await current.GetAsync();
        if (FolderListing(state, paths, path) is not { } folder)
            return TypedResults.NotFound();
        var own = await OwnOrderAsync(folderOrders, state, path, cancellationToken);
        var listing = browser.List(PageOf(query, options.CurrentValue.Browse), OrderOf(query, own), folder.Filter);
        if (listing is null)
        {
            // Said apart from a missing sub-folder: the whole library is gone, and an administrator can pick another.
            return LibraryPaths.NormalizeRelative(path) is "" && !Directory.Exists(paths.Root)
                ? TypedResults.Problem(
                    $"The library folder {paths.Root} does not exist on the server.",
                    statusCode: StatusCodes.Status404NotFound,
                    type: LibraryEndpoints.LibraryRootMissingType
                )
                : TypedResults.NotFound();
        }

        listing = ListingAccess.Mark(listing, state, library, workFolder, path) with { FolderOrder = own };
        // Shown to everyone: it tells why a folder has no thumbnails or isn't found by searches.
        listing = FolderExclusions.Of(options.CurrentValue).Mark(listing);

        listing = await TryMarkIndexDataAsync(index, listing, loggerFactory, path, cancellationToken);
        var logger = loggerFactory.CreateLogger(typeof(LibraryEndpoints));
        listing = listing with
        {
            Items = await ListingMarks.AttachAsync(marks, state, listing.Items, logger, cancellationToken),
        };

        // Scan as you go: after the first page, in the background; the listings are told when the index changed.
        if (offset <= 0)
            indexing.Listed(listing.Path);
        return TypedResults.Ok(listing);
    }

    /// <summary>The page <paramref name="query"/> asks, its size within the server's bounds.</summary>
    private static FolderPageAsk PageOf(BrowseQuery query, BrowseOptions page) =>
        new(
            query.Path,
            Math.Max(0, query.Offset),
            Clamp(query.Limit, page.DefaultPageSize, page.MaxPageSize),
            NameFilter.Of(query.NameFilter)
        );

    /// <summary>The account's own order of the folder when asked for and kept, else the sort asked.</summary>
    private static ListingOrder OrderOf(BrowseQuery query, ListingOrder? own)
    {
        if (query.FolderOrder && own is not null)
            return own;
        // Parsed by hand: enum binding of query values is case-sensitive and the client sends "size", "name"...
        var field = Enum.TryParse<SortField>(query.Sort, ignoreCase: true, out var parsed) ? parsed : SortField.Name;
        return new ListingOrder(field, query.Desc);
    }

    /// <summary>400 for a name filter longer than any name.</summary>
    internal static ProblemHttpResult NameFilterTooLong() =>
        TypedResults.Problem(
            $"The filter can be at most {NameFilter.MaxLength} characters long.",
            statusCode: StatusCodes.Status400BadRequest
        );

    /// <summary>The order the signed-in account keeps for the folder <paramref name="path"/>; null for none.</summary>
    private static async Task<ListingOrder?> OwnOrderAsync(
        FolderOrderService folderOrders,
        AccessState state,
        string? path,
        CancellationToken cancellationToken
    ) =>
        state is { User: { } user }
        && state.Has(Rights.FolderOrder)
        && LibraryPaths.NormalizeRelative(path) is { } folder
            ? await folderOrders.GetAsync(user.Id, state.TenantId, folder, cancellationToken)
            : null;

    /// <summary>
    /// The listing with the index's tags and resolutions and the folder's default tags; as far as it got when the
    /// index can't be read (logged): browsing works without it.
    /// </summary>
    private static async Task<DirectoryListing> TryMarkIndexDataAsync(
        BrowseIndex index,
        DirectoryListing listing,
        ILoggerFactory loggerFactory,
        string? path,
        CancellationToken cancellationToken
    )
    {
        try
        {
            listing = listing with { Items = await index.Tags.AttachIndexDataAsync(listing.Items, cancellationToken) };
            // As the files' tags: the tags the files put here get.
            listing = await index.DefaultTags.MarkAsync(listing, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            loggerFactory
                .CreateLogger(typeof(LibraryEndpoints))
                .LogWarning(ex, "Cannot read the tags and resolutions of {Path}", path);
        }
        return listing;
    }

    private static async Task<Results<Ok<FolderSiblings>, NotFound>> SiblingsAsync(
        [AsParameters] LibraryRequest library,
        string? path = null,
        string? sort = null,
        bool desc = false
    )
    {
        var (browser, paths, current, _, _, _, _) = library;
        var sortField = Enum.TryParse<SortField>(sort, ignoreCase: true, out var parsed) ? parsed : SortField.Name;
        var state = await current.GetAsync();
        ListingFilter? filter = null;
        if (!state.Access.FolderPolicy.IsUnrestricted)
        {
            if (state.At(paths, path) is not { IsVisible: true } || Canonical(paths, path) is not { } folder)
                return TypedResults.NotFound();
            var parent = folder.Contains('/') ? folder[..folder.LastIndexOf('/')] : string.Empty;
            if (folder.Length > 0 && FolderListing(state, paths, parent) is { } listing)
                filter = listing.Filter;
        }
        var siblings = browser.Siblings(path, sortField, desc, filter);
        return siblings is null ? TypedResults.NotFound() : TypedResults.Ok(siblings);
    }

    /// <summary>The path as the file system names it, root-relative; null when not a path of the library.</summary>
    private static string? Canonical(LibraryPaths paths, string? path) =>
        paths.TryResolve(path, out var full) ? paths.ToRelative(full) : null;

    /// <summary>
    /// Whether the subject may list <paramref name="path"/> (also when it only leads to what it sees), and what the
    /// listing leaves out; null when it may not.
    /// </summary>
    internal static (ListingFilter? Filter, bool PathOnly)? FolderListing(
        AccessState state,
        LibraryPaths paths,
        string? path
    )
    {
        if (state.Access.FolderPolicy.IsUnrestricted)
            return (null, false);
        if (state.At(paths, path) is not { IsVisible: true } access || Canonical(paths, path) is not { } folder)
            return null;
        return (state.ListingFilterOf(folder, access), access.PathOnly);
    }

    private static async Task<Results<Ok<IReadOnlyList<FolderCover>>, ValidationProblem>> CoversAsync(
        LibraryBrowser browser,
        ThumbnailService thumbnails,
        LibraryPaths paths,
        CurrentAccess current,
        FolderCoversRequest? request
    )
    {
        var folders = request?.Paths ?? [];
        if (folders.Count > LibraryBrowser.MaxCoverPaths)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["paths"] = [$"At most {LibraryBrowser.MaxCoverPaths} paths."] }
            );
        }

        var state = await current.GetAsync();
        if (state.Access.FolderPolicy.IsUnrestricted)
            return TypedResults.Ok(browser.Covers(folders, videos: thumbnails.IsAvailable));
        // A folder only on the way to others shows nothing of its own.
        var covers = browser.Covers(
            folders.Where(f => state.Sees(paths, f ?? string.Empty)),
            videos: thumbnails.IsAvailable
        );
        return TypedResults.Ok<IReadOnlyList<FolderCover>>([
            .. covers.Select(c => c with { Items = [.. c.Items.Where(i => state.Sees(paths, i.Path))] }),
        ]);
    }

    private static async Task<Results<Ok<SearchResults>, NotFound>> SearchAsync(
        FileSearchService search,
        AccountMarks marks,
        [AsParameters] LibraryRequest library,
        [AsParameters] LibrarySearchQuery query,
        CancellationToken cancellationToken
    )
    {
        var (_, paths, current, _, options, loggerFactory, _) = library;
        var (q, path, after, limit, sort, desc, picturesAndVideos) = query;
        var sortField = Enum.TryParse<SortField>(sort, ignoreCase: true, out var parsed) ? parsed : SortField.Path;
        var page = options.CurrentValue.Search;
        var state = await current.GetAsync();
        if (state.At(paths, path) is not { IsVisible: true })
            return TypedResults.NotFound();
        var ask = new SearchAsk
        {
            Query = q,
            Folder = path,
            After = string.IsNullOrEmpty(after) ? null : after,
            Limit = Clamp(limit, page.DefaultPageSize, page.MaxPageSize),
            Order = new ListingOrder(sortField, desc),
            Visible = state.Visible(),
            Account = state.FavouritesAccount(),
            PlaybackAccount = state.PlaybackAccount(),
            PicturesAndVideos = picturesAndVideos,
        };
        var results = await search.SearchAsync(ask, cancellationToken);
        if (results is null)
            return TypedResults.NotFound();
        var logger = loggerFactory.CreateLogger(typeof(LibraryEndpoints));
        var items = await ListingMarks.AttachAsync(
            marks,
            state,
            state.Seen(paths, results.Items),
            logger,
            cancellationToken
        );
        return TypedResults.Ok(results with { Items = items });
    }

    private static int Clamp(int? requested, int fallback, int max) =>
        Math.Clamp(requested ?? fallback, 1, Math.Max(1, max));
}
