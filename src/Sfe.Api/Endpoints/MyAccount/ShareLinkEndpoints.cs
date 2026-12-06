using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// The links an account gave to external players (audit B9, <see cref="ShareLinkStore"/>): listed and revoked one by
/// one by their maker; all of an account's revoked by its administrators, under the rule of passwords (a space's
/// administrator only for an account of that space alone).
/// </summary>
public static class ShareLinkEndpoints
{
    private const string RevokeTheirsDescription = """
        Revokes the account's links to external players and ends its public shares; answers how many links of both
        kinds stopped.
        """;

    /// <summary>Maps the share link routes (<c>/me/share-links</c>…).</summary>
    public static RouteGroupBuilder MapShareLinkEndpoints(this RouteGroupBuilder api)
    {
        var mine = api.MapGroup("/me/share-links").WithTags("Share links").RequireRight(Rights.ExternalPlayer);
        mine.MapGet("/", ListOwnAsync)
            .FolderScoped("the account's own links, the paths as they were given")
            .WithName("GetOwnShareLinks")
            .WithSummary("The links the signed-in account gave to external players that still work, newest first.")
            .WithDescription($"Pages of {ShareLinkStore.PageSize}: `before` is the `next` of the previous page.");
        mine.MapDelete("/{id:long}", RevokeOwnAsync)
            .NotLibraryPaths()
            .WithName("RevokeOwnShareLink")
            .WithSummary("Revokes one of the account's links: the player gets 403 from now on.");

        var theirs = api.MapGroup("/access/users/{id:int}/share-links")
            .WithTags("Share links")
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers);
        theirs
            .MapGet("/", ListTheirsAsync)
            .FolderScoped("an administrator's view of the account's links")
            .WithName("GetAccountShareLinks")
            .WithSummary("The links an account gave that still work (its administrators).");
        theirs
            .MapDelete("/", RevokeTheirsAsync)
            .NotLibraryPaths()
            .WithName("RevokeAccountShareLinks")
            .WithSummary("Revokes every link an account gave (its administrators).")
            .WithDescription(RevokeTheirsDescription);
        return api;
    }

    private static async Task<Results<Ok<ShareLinkPage>, NotFound>> ListOwnAsync(
        ShareLinkStore links,
        CurrentAccess current,
        CancellationToken cancellationToken,
        long? before = null
    ) =>
        (await current.GetAsync()).User is { } user
            ? TypedResults.Ok(await links.ListAsync(user.Id, before, cancellationToken))
            : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> RevokeOwnAsync(
        ShareLinkStore links,
        CurrentAccess current,
        long id,
        CancellationToken cancellationToken
    ) =>
        (await current.GetAsync()).User is { } user && await links.RevokeAsync(user.Id, id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static async Task<Results<Ok<ShareLinkPage>, NotFound, ForbidHttpResult>> ListTheirsAsync(
        [AsParameters] ShareLinkServices services,
        int id,
        CancellationToken cancellationToken,
        long? before = null
    )
    {
        var (links, accounts, current, _) = services;
        if (await AccountReach.CheckAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        return TypedResults.Ok(await links.ListAsync(id, before, cancellationToken));
    }

    private static async Task<Results<Ok<int>, NotFound, ForbidHttpResult>> RevokeTheirsAsync(
        HttpContext context,
        [AsParameters] ShareLinkServices services,
        int id,
        CancellationToken cancellationToken
    )
    {
        var (links, accounts, current, publicShares) = services;
        if (await AccountReach.CheckAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        var revoked = await links.RevokeAllAsync(id, cancellationToken);
        var ended = await publicShares.EndAllOfAccountAsync(id, cancellationToken);
        var logger = context
            .RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(ShareLinkEndpoints));
        var actor = (await current.GetAsync()).User?.UserName;
        logger.LogSecurityWarning("Share links: {Count} of account {Account} revoked by {Actor}", revoked, id, actor);
        if (ended > 0)
            logger.LogSecurityWarning("Public shares: {Count} of account {Account} ended by {Actor}", ended, id, actor);
        return TypedResults.Ok(revoked + ended);
    }
}
