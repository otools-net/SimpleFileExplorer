using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;

namespace Otools.Net.Sfe.Api.Endpoints.Collections;

/// <summary>
/// The files of a collection (agents/docs/features/collections.md): listed page by page in its order, added, taken
/// out and moved. Each person sees only the files that they may see.
/// </summary>
public static class CollectionItemEndpoints
{
    /// <summary>How many files a page gives when the caller doesn't say.</summary>
    public const int DefaultPageSize = 100;

    private static readonly string ItemsDescription = $"""
        The files in the collection's order, `limit` at a time ({DefaultPageSize} when left out, at most
        {CollectionLimits.MaxPageSize}), each page from the `next` of the one before (`after`). Only the files that
        the asker sees are listed and counted (`total`, on the first page): a page may hold fewer than `limit` files.
        Shaped as a page of search results, with an empty `query`.
        """;

    private static readonly string AddDescription = $"""
        Up to {CollectionLimits.MaxFilesPerChange} files at once, in the order given, before `before` (left out: at
        the end). Files already in the collection stay where they are. A collection holds at most
        {CollectionLimits.MaxItems} files. A file not indexed yet is indexed (its folder only) first.
        """;

    /// <summary>Maps the routes of a collection's files under <paramref name="collections"/>.</summary>
    internal static void MapCollectionItemEndpoints(this RouteGroupBuilder collections)
    {
        collections
            .MapGet("/{id:int}/items", PageAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("only the files the asker sees")
            .WithName("GetCollectionItems")
            .WithSummary("A page of a collection's files, in its order.")
            .WithDescription(ItemsDescription);

        collections
            .MapPost("/{id:int}/items", AddAsync)
            .RequireRight(Rights.EditCollections)
            .FolderScoped("collections.edit at every file, else nothing changes")
            .WithName("AddCollectionItems")
            .WithSummary("Adds files to one of the account's collections.")
            .WithDescription(AddDescription);

        collections
            .MapPost("/{id:int}/items/remove", RemoveAsync)
            .RequireRight(Rights.EditCollections)
            .FolderScoped("only files the account sees are taken out")
            .WithName("RemoveCollectionItems")
            .WithSummary("Takes files out of one of the account's collections; they stay in the library.");

        collections
            .MapPut("/{id:int}/order", MoveAsync)
            .RequireRight(Rights.EditCollections)
            .FolderScoped("only files the account sees are moved")
            .WithName("MoveCollectionItems")
            .WithSummary("Moves files of one of the account's collections, together, before another of its files.")
            .WithDescription("The files keep their order among themselves. `before` left out: to the end.");
    }

    private static async Task<Results<Ok<SearchResults>, NotFound, ValidationProblem>> PageAsync(
        [AsParameters] CollectionServices services,
        AccountMarks marks,
        ILoggerFactory loggerFactory,
        int id,
        string? after,
        int? limit,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        if (await CollectionAccess.SeenAsync(services.Store, state, id, cancellationToken) is null)
            return TypedResults.NotFound();
        var size = Math.Clamp(limit ?? DefaultPageSize, 1, CollectionLimits.MaxPageSize);
        var visible = state.Visible();
        var page = await services.Reader.PageAsync(id, visible, after, size, cancellationToken);
        if (page is null)
            return CollectionAccess.Problem("after", "This is not the cursor of a page of the collection.");
        int? total = after is null ? await services.Reader.CountAsync(id, visible, cancellationToken) : null;
        var logger = loggerFactory.CreateLogger(typeof(CollectionItemEndpoints));
        var seen = state.Seen(services.Paths, page.Items);
        var items = await ListingMarks.AttachAsync(marks, state, seen, logger, cancellationToken);
        return TypedResults.Ok(
            new SearchResults("", "", items, size, page.Next is not null, page.Next, total, TotalCapped: false)
        );
    }

    private static async Task<Results<Ok<CollectionView>, ValidationProblem, NotFound, ForbidHttpResult>> AddAsync(
        [AsParameters] CollectionServices services,
        int id,
        CollectionItemsInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var (owned, refusal) = await CollectionAccess.OwnedAsync(services.Store, state, id, cancellationToken);
        if (owned is null)
            return refusal is NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        var (files, errors) = await FilesToAddAsync(services, state, input.Paths ?? [], cancellationToken);
        if (files is null)
            return errors!;
        var before = await BeforeAsync(services, state, input.Before, cancellationToken);
        var added = await services.Writer.AddAsync(id, files, before, cancellationToken);
        if (added.Status is CollectionChange.Full)
            return CollectionAccess.Full();
        if (added.Status is CollectionChange.NotFound)
            return TypedResults.NotFound();
        return TypedResults.Ok(await CollectionEndpoints.FullViewAsync(services, owned, cancellationToken));
    }

    private static async Task<Results<Ok<CollectionView>, NotFound, ForbidHttpResult>> RemoveAsync(
        [AsParameters] CollectionServices services,
        int id,
        CollectionRemoveInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var (owned, refusal) = await CollectionAccess.OwnedAsync(services.Store, state, id, cancellationToken);
        if (owned is null)
            return refusal is NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        var seen = CollectionAccess.SeenFullPaths(state, services.Paths, input.Paths ?? []);
        var ids = await services.Writer.FileIdsAsync(seen, cancellationToken);
        if (await services.Writer.RemoveAsync(id, [.. ids.Values], cancellationToken) is null)
            return TypedResults.NotFound();
        var collection = await services.Store.GetAsync(id, cancellationToken) ?? owned;
        return TypedResults.Ok(await CollectionEndpoints.FullViewAsync(services, collection, cancellationToken));
    }

    private static async Task<Results<NoContent, ValidationProblem, NotFound, ForbidHttpResult>> MoveAsync(
        [AsParameters] CollectionServices services,
        int id,
        CollectionItemsInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var (owned, refusal) = await CollectionAccess.OwnedAsync(services.Store, state, id, cancellationToken);
        if (owned is null)
            return refusal is NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        var requested = input.Paths ?? [];
        if (requested.Count is 0 or > CollectionLimits.MaxFilesPerChange)
        {
            return CollectionAccess.Problem(
                "paths",
                $"Name from 1 to {CollectionLimits.MaxFilesPerChange} files of the collection to move."
            );
        }
        var seen = CollectionAccess.SeenFullPaths(state, services.Paths, requested);
        var ids = await services.Writer.FileIdsAsync(seen, cancellationToken);
        var before = await BeforeAsync(services, state, input.Before, cancellationToken);
        var status = await services.Writer.MoveAsync(id, [.. ids.Values], before, cancellationToken);
        return status is CollectionChange.NotFound ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>
    /// The index ids of files to put into a collection, in their order, indexing those not indexed yet; else why they
    /// can't be (every file must be one where the asker has collections.edit).
    /// </summary>
    internal static async Task<(List<int>? Files, ValidationProblem? Errors)> FilesToAddAsync(
        CollectionServices services,
        AccessState state,
        IReadOnlyList<string> requested,
        CancellationToken cancellationToken
    )
    {
        if (!state.AllowsAll(services.Paths, requested, Rights.EditCollections))
            return (null, MarkRoutes.NotAllFiles());
        var (files, errors) = await services.Writer.IndexAsync(requested, cancellationToken);
        return files is null ? (null, MarkRoutes.Refused(errors)) : (files, null);
    }

    /// <summary>The index id of the file named to go before; null when none is named, or it isn't one the asker sees.</summary>
    private static async Task<int?> BeforeAsync(
        CollectionServices services,
        AccessState state,
        string? before,
        CancellationToken cancellationToken
    )
    {
        if (before is null)
            return null;
        var seen = CollectionAccess.SeenFullPaths(state, services.Paths, [before]);
        var ids = await services.Writer.FileIdsAsync(seen, cancellationToken);
        return ids.Count == 0 ? null : ids.Values.Single();
    }
}
