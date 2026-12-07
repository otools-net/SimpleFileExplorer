using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// The routes that people without an account use to open public shares (agents/docs/features/public-shares.md, §4):
/// open a share with the token of its link (and its password) to get a pass, then read it with that pass. Each request
/// is answered as the share's owner now, narrowed to the share (<see cref="SharedGate"/>, <see cref="SharedScope"/>);
/// the visitor's own session, if any, plays no part. Every refusal of a share is one answer (404 <c>share-gone</c>).
/// </summary>
public static partial class SharedEndpoints
{
    private const string Scoped =
        "the share's owner: files.view and files.share at each path, as the rules are now, "
        + "only at or below the share's target";

    private const string OpenDescription = """
        Send the token that follows `share#` in the link, and the password when the share has one. Without a needed
        password the answer is only `needsPassword`. When it opens, the answer sets a cookie (the pass) for the
        share's routes, `shared/{id}/…`, for 12 hours. Wrong tokens and passwords count against the address, which
        then waits (429). A token that opens nothing answers 404 `share-gone`, whatever the reason.
        """;

    private const string ItemsDescription = """
        `path` names a folder of the share (empty: the shared folder), from the shared folder; in a share of items it
        starts with the item's position (`3`, `3/sub`), and an empty `path` lists the items. Pages of 200: `from` is
        the previous page's `next`. Sub-folders are listed only when the share shows them. A link to a collection
        lists its files in the collection's order, as they are now (`path` empty, or a file's id): `after` is the
        previous page's `after`.
        """;

    /// <summary>Maps the guests' routes of public shares (<c>/shared</c>).</summary>
    public static RouteGroupBuilder MapSharedEndpoints(this RouteGroupBuilder api)
    {
        var shared = api.MapGroup("/" + ApiRoutes.Shared)
            .WithTags("Public shares for guests")
            .AllowAnonymous()
            .WithMetadata(new RightMetadata([Rights.Share]))
            .FolderScoped(Scoped);
        shared
            .MapPost("/open", OpenAsync)
            .RequireRateLimiting(SharedLimits.Open)
            .WithName("OpenPublicShare")
            .WithSummary("Opens a public share with the token of its link: answers the share and gives its pass.")
            .WithDescription(OpenDescription);
        shared
            .MapGet("/{id:long}", SummaryAsync)
            .WithName("GetPublicShare")
            .WithSummary("The share the request's pass opened: its name, kind and options.");
        shared
            .MapGet("/{id:long}/items", ItemsAsync)
            .WithName("GetPublicShareItems")
            .WithSummary("A page of a shared folder, or of the items of a share.")
            .WithDescription(ItemsDescription);
        MapFiles(shared);
        MapDrop(shared);
        return api;
    }

    private static async Task<Results<Ok<SharedOpened>, ProblemHttpResult>> OpenAsync(
        SharedOpening opening,
        HttpContext context,
        SharedOpenInput input
    )
    {
        var (outcome, scope) = await opening.OpenAsync(context, input);
        return outcome switch
        {
            SharedOpening.Outcome.Opened => TypedResults.Ok(
                new SharedOpened(false, await SummaryOfAsync(scope!, context.RequestAborted))
            ),
            SharedOpening.Outcome.NeedsPassword => TypedResults.Ok(new SharedOpened(true, null)),
            SharedOpening.Outcome.WrongPassword => SharedProblems.WrongPassword(),
            SharedOpening.Outcome.Throttled => SharedProblems.Throttled(),
            _ => SharedProblems.Gone(),
        };
    }

    private static async Task<Results<Ok<SharedSummary>, ProblemHttpResult>> SummaryAsync(
        [AsParameters] SharedServices services,
        long id
    ) =>
        await services.Gate.PassedAsync(services.Context, id, SharedUse.Summary) is { } scope
            ? TypedResults.Ok(await SummaryOfAsync(scope, services.Context.RequestAborted))
            : SharedProblems.Gone();

    private static async Task<Results<Ok<SharedItemPage>, ProblemHttpResult>> ItemsAsync(
        [AsParameters] SharedServices services,
        long id,
        string? path = null,
        int from = 0,
        string? after = null
    )
    {
        var context = services.Context;
        if (await services.Gate.PassedAsync(context, id) is not { } scope)
            return SharedProblems.Gone();
        var page = scope.Share.IsCollection
            ? await CollectionPageAsync(scope, path, after, context.RequestAborted)
            : SharedListings.Page(scope, path, from);
        return page is not null ? TypedResults.Ok(page) : SharedProblems.Gone();
    }

    /// <summary>A page of a collection's files, or its file of the id <paramref name="path"/> alone.</summary>
    private static async Task<SharedItemPage?> CollectionPageAsync(
        SharedScope scope,
        string? path,
        string? after,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrEmpty(path))
            return await SharedCollections.PageAsync(scope, after, cancellationToken);
        return
            await scope.ResolveAsync(path, cancellationToken) is { } place
            && SharedListings.ItemOf(scope, place) is { } file
            ? new SharedItemPage([file], 1, null)
            : null;
    }

    /// <summary>The share as its guests see it; a collection's name and count as they are now.</summary>
    private static async Task<SharedSummary> SummaryOfAsync(SharedScope scope, CancellationToken cancellationToken)
    {
        var summary = Summary(scope);
        if (scope.Collection is not { } collection)
            return summary;
        return summary with
        {
            Name = scope.Share.Label ?? collection.Name,
            ItemCount = await SharedCollections.CountAsync(scope, cancellationToken),
        };
    }

    /// <summary>The share as its guests see it.</summary>
    private static SharedSummary Summary(SharedScope scope)
    {
        var share = scope.Share;
        var target = share.Kind == PublicShareKind.Items ? null : scope.Target(out _);
        var name = share.Label
            ?? (
                target is null ? "Shared files" : Path.GetFileName(target.FullPath.TrimEnd(Path.DirectorySeparatorChar))
            );
        return new SharedSummary
        {
            Id = share.Id,
            Name = name,
            Kind = share.Kind,
            AllowDownload = share.AllowDownload,
            ShowSubfolders = share.ShowSubfolders,
            DownloadsLeft = share.DownloadLimit is { } limit ? Math.Max(0, limit - share.DownloadCount) : null,
            Expires = share.Expires,
            ItemCount = share.Items.Count,
            File =
                share.Kind == PublicShareKind.File && target is not null ? SharedListings.ItemOf(scope, target) : null,
            MaxFileBytes = share.IsDrop ? SharedDrops.MaxFileBytes(scope) : null,
        };
    }
}
