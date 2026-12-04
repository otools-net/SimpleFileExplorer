using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>The account's quick links (<c>api/me/quick-links</c>).</summary>
public static class QuickLinkEndpoints
{
    private static readonly string AddQuickLinksDescription = $"""
        Every new path must be a folder or file of the library. A list holds at most {QuickLinkService.MaxLinks}
        links: an addition going past it is refused as a whole. `ids` names links already in the list (search links
        too) to move to `position`.
        """;

    /// <summary>Maps the quick link routes (<c>/me/quick-links</c>…).</summary>
    public static RouteGroupBuilder MapQuickLinkEndpoints(this RouteGroupBuilder api)
    {
        var links = api.MapGroup("/me/quick-links").WithTags("Quick links").RequireRight(Rights.QuickLinks);

        links
            .MapGet("/", ListAsync)
            .FolderScoped("links to what the subject doesn't see show as missing")
            .WithName("GetQuickLinks")
            .WithSummary(
                "The signed-in user's quick links in the library, in order, with whether each one is still there."
            );

        links
            .MapPost("/", Add)
            .FolderScoped("new links only to what the subject sees")
            .WithName("AddQuickLinks")
            .WithSummary(
                "Adds folders and files to the quick links, or moves those already there; answers the whole list."
            )
            .WithDescription(AddQuickLinksDescription);

        links
            .MapDelete("/", RemoveAsync)
            .FolderScoped("removes a link of the subject's own list, wherever it leads")
            .WithName("RemoveQuickLink")
            .WithSummary(
                "Removes the quick link `id`, or the one to `path` (the folder or file stays); answers the whole list."
            );

        links.MapSearchLinkEndpoints();
        return api;
    }

    private static async Task<Results<Ok<IReadOnlyList<QuickLinkView>>, ForbidHttpResult>> ListAsync(
        QuickLinkService service,
        CurrentAccess current,
        LibraryPaths paths,
        MediaClassifier classifier,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        return TypedResults.Ok(
            View(await service.GetAsync(user.Id, state.TenantId, cancellationToken), paths, classifier, state)
        );
    }

    private static async Task<
        Results<Ok<IReadOnlyList<QuickLinkView>>, ValidationProblem, NotFound, ForbidHttpResult>
    > Add([AsParameters] QuickLinkServices services, QuickLinkAdd input, CancellationToken cancellationToken)
    {
        var (service, current, paths, classifier) = services;
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        var requested = input.Paths ?? [];
        var ids = input.Ids ?? [];
        if (requested.Count + ids.Count == 0)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["paths"] = ["Name at least one folder or file."] }
            );
        }

        if (requested.Count > QuickLinkService.MaxLinks)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["paths"] = [TooMany] });

        // Links already there may point to something gone: they can still move.
        var list = await service.GetAsync(user.Id, state.TenantId, cancellationToken);
        var known = list.Where(l => l.Search is null).ToDictionary(l => l.Path, LibraryPaths.PathComparer);
        var entries = new List<QuickLinkEntry>();
        foreach (var id in ids)
        {
            if (list.FirstOrDefault(l => l.Id == id) is not { } link)
                return TypedResults.NotFound();
            entries.Add(link);
        }
        foreach (var raw in requested)
        {
            if (LibraryPaths.NormalizeRelative(raw) is not { } path)
                return TypedResults.NotFound();
            if (known.TryGetValue(path, out var existing))
            {
                entries.Add(existing);
            }
            else if (
                paths.TryResolve(path, out var full)
                && (Directory.Exists(full) || File.Exists(full))
                && state.At(paths, path) is { IsVisible: true }
            )
            {
                entries.Add(new QuickLinkEntry(path, Directory.Exists(full)));
            }
            else
            {
                return TypedResults.NotFound();
            }
        }

        var (status, links) = await service.AddAsync(
            user.Id,
            state.TenantId,
            entries,
            input.Position,
            cancellationToken
        );
        return status == QuickLinkAddStatus.Full
            ? TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["paths"] = [TooMany] })
            : TypedResults.Ok(View(links, paths, classifier, state));
    }

    private static async Task<Results<Ok<IReadOnlyList<QuickLinkView>>, ForbidHttpResult>> RemoveAsync(
        [AsParameters] QuickLinkServices services,
        string? path,
        CancellationToken cancellationToken,
        int? id = null
    )
    {
        var (service, current, paths, classifier) = services;
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        var links = id is { } linkId
            ? await service.RemoveIdAsync(user.Id, state.TenantId, linkId, cancellationToken)
            : await service.RemoveAsync(
                user.Id,
                state.TenantId,
                LibraryPaths.NormalizeRelative(path) ?? path ?? "",
                cancellationToken
            );
        return TypedResults.Ok(View(links, paths, classifier, state));
    }

    internal static readonly string TooMany =
        $"The quick links can hold at most {QuickLinkService.MaxLinks} links. Remove some links first.";

    /// <summary>
    /// The links as the sidebar shows them; one leading where the subject no longer sees is shown as missing.
    /// </summary>
    internal static IReadOnlyList<QuickLinkView> View(
        IReadOnlyList<QuickLinkEntry> links,
        LibraryPaths paths,
        MediaClassifier classifier,
        AccessState state
    ) =>
        [
            .. links.Select(link =>
            {
                var name = link.Path.Length == 0 ? paths.RootName : link.Path[(link.Path.LastIndexOf('/') + 1)..];
                var exists =
                    paths.TryResolve(link.Path, out var full)
                    && (link.IsFolder ? Directory.Exists(full) : File.Exists(full))
                    && state.At(paths, link.Path) is { IsVisible: true };
                if (link.Search is { } search)
                {
                    return new QuickLinkView(link.Path, search.Name, ItemKind.Directory, null, exists, link.Id)
                    {
                        Query = search.Query,
                        Order = search.Order,
                    };
                }
                if (link.IsFolder)
                    return new QuickLinkView(link.Path, name, ItemKind.Directory, null, exists, link.Id);
                var extension = LibraryBrowser.NormalizeExtension(Path.GetExtension(name));
                return new QuickLinkView(link.Path, name, classifier.Classify(extension), extension, exists, link.Id);
            }),
        ];
}
