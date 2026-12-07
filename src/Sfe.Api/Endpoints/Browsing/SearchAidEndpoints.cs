using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Search.Facets;
using Otools.Net.Sfe.Core.Search.Suggestions;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// What helps write a search: suggestions for the word being typed, and the files of a search counted by value
/// (agents/docs/features/search-filters.md).
/// </summary>
internal static class SearchAidEndpoints
{
    private static readonly string SuggestDescription = $"""
        `q` is the word being typed (one term: `ta`, `t:hol`, `-artist:ni`, `e:j`), `path` the folder searched.
        A word alone gets the names of the terms starting with it (`kind: term`), the tags whose name, shorthand
        or alias starts with it (`tag`, as a `t:` term; only with tags.view) and the folders below `path` whose
        name starts with it (`folder`, with their `path`, opened rather than searched). After a term's name: its
        values (`value`): fixed ones (`type:`, `fav:`, `rating:`…), tags (`t:`), artists (`artist:`) and
        extensions (`e:`) found below `path`. A leading `-` or `*` is kept in `text`, which replaces the word.
        At most {SearchSuggestionService.MaxPerKind} of each kind, read on the index by prefix; what is found in
        {SearchSuggestionService.DefaultTimeout.TotalSeconds:0} seconds. Cameras, albums and genres are not
        suggested (no index).
        """;

    private static readonly string FacetsDescription = $"""
        Counts the files a search (`q`, `path`, as for `/search`) finds by kind (`type:`), extension (`e:`), year
        taken (`taken:`) and tag set on the file (`t:`; hidden tags left out), most first (years newest first),
        {SearchFacetService.DefaultMaxFiles.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} files at
        most: above that, `tooMany` with nothing counted (`total` is then one more than that). `timedOut` when the
        counts took more than {SearchFacetService.DefaultTimeout.TotalSeconds:0} seconds. Each count gives the
        `term` that keeps only those files.
        """;

    /// <summary>Maps <c>search/suggest</c> and <c>search/facets</c>.</summary>
    internal static void MapSearchAids(RouteGroupBuilder api)
    {
        api.MapGet("/search/suggest", SuggestAsync)
            .RequireRateLimiting(RequestLimits.Suggest)
            .RequireRight(Rights.Browse)
            .FolderScoped("404 for a scope the subject doesn't see; folders and values only from what it sees")
            .WithName("SuggestSearchTerms")
            .WithTags("Library")
            .WithSummary("Suggestions for the word being typed in the search box.")
            .WithDescription(SuggestDescription);

        api.MapGet("/search/facets", FacetsAsync)
            .RequireRateLimiting(RequestLimits.Search)
            .RequireRight(Rights.Browse)
            .FolderScoped("404 for a scope the subject doesn't see; only the files it sees are counted")
            .WithName("CountSearchFacets")
            .WithTags("Library")
            .WithSummary("The files of a search counted by kind, extension, year taken and tag.")
            .WithDescription(FacetsDescription);
    }

    private static async Task<Results<Ok<IReadOnlyList<SearchSuggestion>>, NotFound>> SuggestAsync(
        SearchSuggestionService suggestions,
        [AsParameters] LibraryRequest library,
        [AsParameters] SearchAidQuery query,
        CancellationToken cancellationToken
    )
    {
        var (_, paths, current, _, _, _, _) = library;
        var state = await current.GetAsync();
        if (state.At(paths, query.Path) is not { IsVisible: true })
            return TypedResults.NotFound();
        var ask = new SuggestAsk
        {
            Text = query.Q,
            Folder = query.Path,
            Visible = state.Visible(),
            Tags = state.Has(Rights.ViewTags),
        };
        var found = await suggestions.SuggestAsync(ask, cancellationToken);
        return found is null ? TypedResults.NotFound() : TypedResults.Ok(found);
    }

    private static async Task<Results<Ok<SearchFacets>, NotFound>> FacetsAsync(
        SearchFacetService facets,
        [AsParameters] LibraryRequest library,
        [AsParameters] SearchAidQuery query,
        CancellationToken cancellationToken
    )
    {
        var (_, paths, current, _, _, _, _) = library;
        var state = await current.GetAsync();
        if (state.At(paths, query.Path) is not { IsVisible: true })
            return TypedResults.NotFound();
        var ask = new SearchAsk
        {
            Query = query.Q,
            Folder = query.Path,
            Limit = 1,
            Visible = state.Visible(),
            Account = state.FavouritesAccount(),
            PlaybackAccount = state.PlaybackAccount(),
        };
        var counts = await facets.CountAsync(ask, cancellationToken);
        return counts is null ? TypedResults.NotFound() : TypedResults.Ok(counts);
    }
}
