using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Collections;

namespace Otools.Net.Sfe.Api.Endpoints.Collections;

/// <summary>
/// Collections (albums) of the space's files (agents/docs/features/collections.md): listed, made, renamed, shared,
/// given a cover and deleted. Their files: <see cref="CollectionItemEndpoints"/>.
/// </summary>
public static class CollectionEndpoints
{
    private const string ListDescription = """
        The account's own collections first, then those that the other accounts share with the space, each list by
        name. A visitor sees the shared ones. No counts here: each person sees only the files that they may see, which
        the route of one collection counts.
        """;

    private static readonly string CreateDescription = $"""
        A collection belongs to the account that makes it: that account alone changes it. An account may have
        {CollectionLimits.MaxPerAccount} collections. `paths` puts files into it at once, as adding them would.
        """;

    /// <summary>Maps the routes of collections (<c>/collections</c>…).</summary>
    public static RouteGroupBuilder MapCollectionEndpoints(this RouteGroupBuilder api)
    {
        var collections = api.MapGroup("/collections").WithTags("Collections");

        collections
            .MapGet("/", ListAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("a cover is given only when the asker sees it")
            .WithName("GetCollections")
            .WithSummary("The collections the asker sees: its own and those shared with the space.")
            .WithDescription(ListDescription);

        collections
            .MapPost("/", CreateAsync)
            .RequireRight(Rights.EditCollections)
            .FolderScoped("collections.edit at every file put into it")
            .WithName("CreateCollection")
            .WithSummary("Makes a collection, with files in it or empty.")
            .WithDescription(CreateDescription);

        collections
            .MapGet("/{id:int}", GetAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("counts only the files the asker sees")
            .WithName("GetCollection")
            .WithSummary("A collection, with how many of its files the asker sees.");

        collections
            .MapPut("/{id:int}", UpdateAsync)
            .RequireRight(Rights.EditCollections)
            .FolderScoped("changes no file")
            .WithName("UpdateCollection")
            .WithSummary("Renames one of the account's collections, or shares it with the space or stops sharing it.");

        collections
            .MapDelete("/{id:int}", DeleteAsync)
            .RequireRight(Rights.EditCollections)
            .FolderScoped("changes no file")
            .WithName("DeleteCollection")
            .WithSummary("Deletes one of the account's collections; its files stay in the library.")
            .WithDescription("The public links to the collection end with it.");

        collections
            .MapPut("/{id:int}/cover", SetCoverAsync)
            .RequireRight(Rights.EditCollections)
            .FolderScoped("the cover must be a file the account sees")
            .WithName("SetCollectionCover")
            .WithSummary("Chooses which of its files a collection shows; null: its first file.");

        collections.MapCollectionItemEndpoints();
        return api;
    }

    private static async Task<Ok<IReadOnlyList<CollectionView>>> ListAsync(
        [AsParameters] CollectionServices services,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var list = await services.Store.ListAsync(state.User?.Id, cancellationToken);
        var covers = await services.Reader.ChosenCoversAsync(list, state.Visible(), cancellationToken);
        var owners = await services.Accounts.ShownNamesAsync([.. list.Select(c => c.OwnerId)], cancellationToken);
        IReadOnlyList<CollectionView> views =
        [
            .. list.Select(c =>
                CollectionAccess.View(c, state, services.Paths, owners, covers.GetValueOrDefault(c.Id))
            ),
        ];
        return TypedResults.Ok(views);
    }

    private static async Task<Results<Ok<CollectionView>, NotFound>> GetAsync(
        [AsParameters] CollectionServices services,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        if (await CollectionAccess.SeenAsync(services.Store, state, id, cancellationToken) is not { } collection)
            return TypedResults.NotFound();
        return TypedResults.Ok(await FullViewAsync(services, collection, cancellationToken));
    }

    private static async Task<Results<Created<CollectionView>, ValidationProblem, ForbidHttpResult>> CreateAsync(
        [AsParameters] CollectionServices services,
        CollectionCreateInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        if (state.User is not { } user)
            return TypedResults.Forbid();
        if (CollectionAccess.ValidName(input.Name) is not { } name)
            return CollectionAccess.BadName();
        (List<int>? fileIds, ValidationProblem? errors) = input.Paths is { Count: > 0 } paths
            ? await CollectionItemEndpoints.FilesToAddAsync(services, state, paths, cancellationToken)
            : ([], null);
        if (fileIds is null)
            return errors!;
        if (await services.Store.CreateAsync(user.Id, name, input.Shared ?? false, cancellationToken) is not { } made)
            return CollectionAccess.TooManyCollections();
        var added =
            fileIds.Count == 0
                ? CollectionChange.Done
                : (await services.Writer.AddAsync(made.Id, fileIds, null, cancellationToken)).Status;
        if (added is CollectionChange.Full)
        {
            // More files than a collection holds: nothing is made.
            await services.Store.DeleteAsync(made.Id, cancellationToken);
            return CollectionAccess.Full();
        }
        var view = await FullViewAsync(services, made, cancellationToken);
        return TypedResults.Created($"{ApiRoutes.Base}/collections/{made.Id}", view);
    }

    private static async Task<Results<Ok<CollectionView>, ValidationProblem, NotFound, ForbidHttpResult>> UpdateAsync(
        [AsParameters] CollectionServices services,
        int id,
        CollectionUpdateInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var (owned, refusal) = await CollectionAccess.OwnedAsync(services.Store, state, id, cancellationToken);
        if (owned is null)
            return refusal is NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        string? name = null;
        if (input.Name is not null && (name = CollectionAccess.ValidName(input.Name)) is null)
            return CollectionAccess.BadName();
        if (await services.Store.UpdateAsync(id, name, input.Shared, cancellationToken) is not { } updated)
            return TypedResults.NotFound();
        return TypedResults.Ok(await FullViewAsync(services, updated, cancellationToken));
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> DeleteAsync(
        [AsParameters] CollectionServices services,
        LibraryShareEndings shareEndings,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var (owned, refusal) = await CollectionAccess.OwnedAsync(services.Store, state, id, cancellationToken);
        if (owned is null)
            return refusal is NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        if (!await services.Store.DeleteAsync(id, cancellationToken))
            return TypedResults.NotFound();
        // Its public links end with it: a collection made later never takes them over.
        await shareEndings.EndCollectionAsync(id);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<CollectionView>, ValidationProblem, NotFound, ForbidHttpResult>> SetCoverAsync(
        [AsParameters] CollectionServices services,
        int id,
        CollectionCoverInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var (owned, refusal) = await CollectionAccess.OwnedAsync(services.Store, state, id, cancellationToken);
        if (owned is null)
            return refusal is NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        int? fileId = null;
        if (input.Path is not null)
        {
            var seen = CollectionAccess.SeenFullPaths(state, services.Paths, [input.Path]);
            var ids = await services.Writer.FileIdsAsync(seen, cancellationToken);
            if (ids.Count == 0)
                return NotAnItem();
            fileId = ids.Values.Single();
        }
        var status = await services.Store.SetCoverAsync(id, fileId, cancellationToken);
        if (status is CollectionChange.NotAnItem)
            return NotAnItem();
        if (status is CollectionChange.NotFound || await services.Store.GetAsync(id, cancellationToken) is not { } c)
            return TypedResults.NotFound();
        return TypedResults.Ok(await FullViewAsync(services, c, cancellationToken));
    }

    /// <summary>The collection with its count and cover as the asker sees them.</summary>
    internal static async Task<CollectionView> FullViewAsync(
        CollectionServices services,
        CollectionInfo collection,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var visible = state.Visible();
        var cover = await services.Reader.CoverAsync(collection, visible, cancellationToken);
        var count = await services.Reader.CountAsync(collection.Id, visible, cancellationToken);
        var owners = await services.Accounts.ShownNamesAsync([collection.OwnerId], cancellationToken);
        return CollectionAccess.View(collection, state, services.Paths, owners, cover) with { Count = count };
    }

    private static ValidationProblem NotAnItem() =>
        CollectionAccess.Problem("path", "The cover must be one of the files of the collection.");
}
