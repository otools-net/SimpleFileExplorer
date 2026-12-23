using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Accounts;
using CreateResult = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Created<Otools.Net.Sfe.Core.Access.Sharing.PublicShareInfo>,
    Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult,
    Microsoft.AspNetCore.Http.HttpResults.NotFound,
    Microsoft.AspNetCore.Http.HttpResults.ForbidHttpResult
>;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// The public shares of the signed-in account (agents/docs/features/public-shares.md): made, listed, changed and ended
/// by their owner. New and changed shares need the space's shares on; listing and ending always work. The routes
/// that guests use come later (<c>api/v1/shared</c>).
/// </summary>
public static class PublicShareEndpoints
{
    private const string CreateDescription = """
        Give exactly one of `path` (a file or folder), `paths` (items, in order), `query` (a search: the files it
        finds now become the items, at most the space's `Shares:MaxItems`) or `collection` (one of the account's own
        collections, read at each visit). The account needs `files.view` and `files.share` at each path. The answer's
        `link` is relative to the app's address. 409 `shares-off` while the space's public shares are off or the
        server is in Local mode.
        """;

    private const string ReceivedDescription = """
        One line per link of the session's space that received files the account wasn't told of: how many arrived
        since. They are marked told, so another page or browser asking at the same time gets none of them: the page
        that takes them records one notification per link. The change feed's `received` event says when to ask.
        """;

    private const string ListDescription = """
        Every space's shares of the account, ended and expired ones too until they are removed 30 days later. Pages
        of 50: `before` is the `next` of the previous page.
        """;

    /// <summary>Maps the routes of the account's public shares (<c>/me/shares</c>).</summary>
    public static RouteGroupBuilder MapPublicShareEndpoints(this RouteGroupBuilder api)
    {
        var mine = api.MapGroup("/me/shares").WithTags("Public shares").RequireRight(Rights.Share);
        mine.MapPost("/", CreateAsync)
            .FolderScoped("only what the owner may view and share")
            .WithName("CreatePublicShare")
            .WithSummary("Makes a link that people without an account can open.")
            .WithDescription(CreateDescription);
        mine.MapGet("/", ListAsync)
            .FolderScoped("the account's own shares, the paths as they were given")
            .WithName("GetOwnPublicShares")
            .WithSummary("The public shares of the signed-in account, newest first.")
            .WithDescription(ListDescription);
        mine.MapGet("/{id:long}", GetAsync)
            .FolderScoped("one of the account's own shares, the paths as they were given")
            .WithName("GetOwnPublicShare")
            .WithSummary("One public share of the account, with its items.");
        mine.MapPatch("/{id:long}", ChangeAsync)
            .NotLibraryPaths()
            .WithName("ChangeOwnPublicShare")
            .WithSummary("Changes the options, password, end date or link of one of the account's public shares.");
        mine.MapPost("/received", TakeReceivedAsync)
            .FolderScoped("the account's own links that receive files, in the session's space")
            .WithName("TakeReceivedFiles")
            .WithSummary("The files that guests sent through the account's links since it was last told; taken once.")
            .WithDescription(ReceivedDescription);
        mine.MapDelete("/{id:long}", EndAsync)
            .NotLibraryPaths()
            .WithName("EndOwnPublicShare")
            .WithSummary("Ends one of the account's public shares: its link stops working.");
        return api;
    }

    private static async Task<CreateResult> CreateAsync(
        [AsParameters] PublicShareServices services,
        [AsParameters] ShareTargetServices targets,
        PublicShareInput input,
        CancellationToken cancellationToken
    )
    {
        if (await services.Current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (!services.SharesOn)
            return SharesOff();

        var context = new ShareTargetContext(state, targets, services.Shares.MaxItems);
        var target = await ShareTargets.ResolveAsync(input, context, cancellationToken);
        if (target.Error is { } error)
            return Refused(error);
        if (target.Verdict != PathVerdict.Allowed)
            return target.Verdict == PathVerdict.Forbidden ? TypedResults.Forbid() : TypedResults.NotFound();

        var draft = Draft(input, target, (state.TenantId, user.Id, services.Shares));
        var made = await services.Store.CreateAsync(draft, services.Shares, cancellationToken);
        if (made.Share is not { } share)
            return Refused(made.Error!);
        share = await services.CollectionNames.FillAsync(share, cancellationToken);
        return TypedResults.Created(ApiRoutes.Location($"me/shares/{share.Id}"), share);
    }

    private static async Task<Results<Ok<PublicSharePage>, ForbidHttpResult>> ListAsync(
        [AsParameters] PublicShareServices services,
        CancellationToken cancellationToken,
        long? before = null
    ) =>
        (await services.Current.GetAsync()).User is { } user
            ? TypedResults.Ok(
                await NamedAsync(
                    services,
                    await services.Queries.ListOwnAsync(user.Id, before, cancellationToken),
                    cancellationToken
                )
            )
            : TypedResults.Forbid();

    /// <summary>The page with the names of the collections its links give.</summary>
    internal static async Task<PublicSharePage> NamedAsync(
        PublicShareServices services,
        PublicSharePage page,
        CancellationToken cancellationToken
    ) => page with { Shares = await services.CollectionNames.FillAsync(page.Shares, cancellationToken) };

    private static async Task<Results<Ok<PublicShareDetail>, NotFound>> GetAsync(
        [AsParameters] PublicShareServices services,
        long id,
        CancellationToken cancellationToken
    ) =>
        (await services.Current.GetAsync()).User is { } user
        && await services.Queries.GetOwnAsync(user.Id, id, cancellationToken) is { } share
            ? TypedResults.Ok(
                share with
                {
                    Share = await services.CollectionNames.FillAsync(share.Share, cancellationToken),
                }
            )
            : TypedResults.NotFound();

    private static async Task<Results<Ok<PublicShareInfo>, ProblemHttpResult, NotFound>> ChangeAsync(
        [AsParameters] PublicShareServices services,
        long id,
        PublicShareUpdate update,
        CancellationToken cancellationToken
    )
    {
        if ((await services.Current.GetAsync()).User is not { } user)
            return TypedResults.NotFound();
        if (!services.SharesOn)
            return SharesOff();
        var changed = await services.Store.ChangeAsync(user.Id, id, Change(update), services.Shares, cancellationToken);
        if (changed.Error is { } error)
            return Refused(error);
        return changed.Share is { } share
            ? TypedResults.Ok(await services.CollectionNames.FillAsync(share, cancellationToken))
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<IReadOnlyList<DropNewsItem>>, ForbidHttpResult>> TakeReceivedAsync(
        [AsParameters] PublicShareServices services,
        DropNews news,
        CancellationToken cancellationToken
    ) =>
        await services.Current.GetAsync() is { User: { } user } state
            ? TypedResults.Ok(await news.TakeAsync(user.Id, state.TenantId, cancellationToken))
            : TypedResults.Forbid();

    private static async Task<Results<NoContent, NotFound>> EndAsync(
        [AsParameters] PublicShareServices services,
        long id,
        CancellationToken cancellationToken
    ) =>
        (await services.Current.GetAsync()).User is { } user
        && await services.Store.EndOwnAsync(user.Id, id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static PublicShareDraft Draft(
        PublicShareInput input,
        ShareTarget target,
        (int TenantId, int UserId, ShareOptions Shares) owner
    ) =>
        new()
        {
            TenantId = owner.TenantId,
            UserId = owner.UserId,
            Kind = target.Kind,
            Path = target.Path,
            Items = target.Items ?? [],
            CollectionId = target.CollectionId,
            Label = input.Label,
            Expires = Utc(input.Expires),
            Password = input.Password,
            AllowDownload = input.AllowDownload,
            ShowSubfolders = input.ShowSubfolders,
            DownloadLimit = input.DownloadLimit,
            DropLimit = target.Kind == PublicShareKind.Drop ? input.DropLimit ?? DefaultDropLimit(owner.Shares) : null,
            DropFileLimit = input.DropFileLimit,
        };

    /// <summary>The total of a link that receives files when none is given: 1 GB, or the space's maximum.</summary>
    private static long DefaultDropLimit(ShareOptions shares)
    {
        const long Gigabyte = 1024L * 1024 * 1024;
        return shares.MaxDropMegabytes > 0 ? Math.Min(Gigabyte, shares.MaxDropMegabytes * 1024L * 1024) : Gigabyte;
    }

    private static PublicShareChange Change(PublicShareUpdate update) =>
        new()
        {
            Label = update.Label,
            Expires = Utc(update.Expires),
            NoExpiry = update.NoExpiry,
            Password = update.Password,
            RemovePassword = update.RemovePassword,
            AllowDownload = update.AllowDownload,
            ShowSubfolders = update.ShowSubfolders,
            DownloadLimit = update.DownloadLimit,
            NoDownloadLimit = update.NoDownloadLimit,
            DropLimit = update.DropLimit,
            DropFileLimit = update.DropFileLimit,
            NoDropFileLimit = update.NoDropFileLimit,
            NewAddress = update.NewAddress,
        };

    /// <summary>A date sent without a zone is taken as UTC, as the API gives its dates.</summary>
    private static DateTime? Utc(DateTime? date) =>
        date is not { } value ? null
        : value.Kind == DateTimeKind.Local ? value.ToUniversalTime()
        : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    /// <summary>409 <c>shares-off</c>: the space's public shares are off, or the server is in Local mode.</summary>
    internal static ProblemHttpResult SharesOff() =>
        TypedResults.Problem(
            "Public shares are off in this space. An administrator can turn them on in the space's settings, on a "
                + "server in External mode.",
            statusCode: StatusCodes.Status409Conflict,
            type: ProblemTypes.SharesOff
        );

    private static ProblemHttpResult Refused(string error) =>
        TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest);
}
