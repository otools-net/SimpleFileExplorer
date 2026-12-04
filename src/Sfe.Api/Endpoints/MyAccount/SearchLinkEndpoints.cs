using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// The saved searches of the quick links (<c>api/me/quick-links/search</c>, <c>PATCH api/me/quick-links/{id}</c>):
/// links that run a search in a folder, in the same list as the links to folders and files.
/// </summary>
public static class SearchLinkEndpoints
{
    private static readonly string AddDescription = $"""
        The search is checked as `GET api/v1/search` checks it: one it refuses (too long, too many terms) is refused
        here with the same answer. `path` must be a folder of the library. The link counts in the
        {QuickLinkService.MaxLinks} links of the list.
        """;

    /// <summary>Maps the search link routes onto the quick links' group.</summary>
    internal static void MapSearchLinkEndpoints(this RouteGroupBuilder links)
    {
        links
            .MapPost("/search", AddAsync)
            .FolderScoped("only a folder the subject sees")
            .WithName("AddSearchLink")
            .WithSummary("Saves a search in the quick links; answers the whole list.")
            .WithDescription(AddDescription);

        links
            .MapPatch("/{id:int}", RenameAsync)
            .FolderScoped("renames a link of the subject's own list, wherever it leads")
            .WithName("RenameSearchLink")
            .WithSummary("Renames a saved search of the quick links; answers the whole list.");
    }

    private static async Task<
        Results<Ok<IReadOnlyList<QuickLinkView>>, ValidationProblem, NotFound, ForbidHttpResult>
    > AddAsync([AsParameters] QuickLinkServices services, QuickLinkSearchAdd input, CancellationToken cancellationToken)
    {
        var (service, current, paths, classifier) = services;
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (Problems(input) is { } problems)
            return TypedResults.ValidationProblem(problems);
        if (SearchedFolder(input.Path, paths, state) is not { } path)
            return TypedResults.NotFound();

        var order = string.IsNullOrEmpty(input.Sort)
            ? null
            : new ListingOrder(Sort(input.Sort)!.Value, input.Descending);
        var search = new SavedSearch(input.Name!.Trim(), input.Query!.Trim(), order);
        var (status, links) = await service.AddAsync(
            user.Id,
            state.TenantId,
            [new QuickLinkEntry(path, true) { Search = search }],
            input.Position,
            cancellationToken
        );
        return status == QuickLinkAddStatus.Full
            ? TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["query"] = [QuickLinkEndpoints.TooMany] }
            )
            : TypedResults.Ok(QuickLinkEndpoints.View(links, paths, classifier, state));
    }

    private static async Task<
        Results<Ok<IReadOnlyList<QuickLinkView>>, ValidationProblem, NotFound, ForbidHttpResult>
    > RenameAsync(
        [AsParameters] QuickLinkServices services,
        int id,
        QuickLinkRename input,
        CancellationToken cancellationToken
    )
    {
        var (service, current, paths, classifier) = services;
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (NameProblem(input.Name) is { } problem)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = [problem] });
        var links = await service.RenameAsync(user.Id, state.TenantId, id, input.Name!.Trim(), cancellationToken);
        return links is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(QuickLinkEndpoints.View(links, paths, classifier, state));
    }

    /// <summary>The folder of the library that a search may search (normalised); null for any other path.</summary>
    private static string? SearchedFolder(string? requested, LibraryPaths paths, AccessState state)
    {
        var path = LibraryPaths.NormalizeRelative(requested ?? "");
        var isFolder = path is not null && paths.TryResolve(path, out var full) && Directory.Exists(full);
        return isFolder && state.At(paths, path!) is { IsVisible: true } ? path : null;
    }

    /// <summary>
    /// What is wrong with the search to save, by field; null when nothing is. A search too large throws
    /// <see cref="SearchTooLargeException"/>, answered as the search route answers it.
    /// </summary>
    private static Dictionary<string, string[]>? Problems(QuickLinkSearchAdd input)
    {
        var problems = new Dictionary<string, string[]>();
        if (NameProblem(input.Name) is { } name)
            problems["name"] = [name];
        if (SearchQuery.Parse(input.Query).Groups.Count == 0)
            problems["query"] = ["Type the search to save."];
        if (!string.IsNullOrEmpty(input.Sort) && Sort(input.Sort) is null)
        {
            problems["sort"] =
            [
                "Choose the order of the matches: path, name, modified, size, type, duration or resolution.",
            ];
        }
        return problems.Count == 0 ? null : problems;
    }

    private static string? NameProblem(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
            return "Give the search a name.";
        if (trimmed.Length > QuickLink.MaxNameLength)
            return $"The name of a search can have at most {QuickLink.MaxNameLength} characters.";
        return trimmed.Any(char.IsControl) ? "The name can't contain control characters." : null;
    }

    /// <summary>The sort named (any case); null for a word that isn't one, or a number.</summary>
    private static SortField? Sort(string word)
    {
        foreach (var field in Enum.GetValues<SortField>())
        {
            if (field.ToString().Equals(word, StringComparison.OrdinalIgnoreCase))
                return field;
        }
        return null;
    }
}
