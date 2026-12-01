using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints;

/// <summary>
/// The links an account gave to external players (audit B9, <see cref="ShareLinkStore"/>): listed and revoked one by
/// one by their maker; all of an account's revoked by its administrators, under the rule of passwords (a space's
/// administrator only for an account of that space alone).
/// </summary>
public static class ShareLinkEndpoints
{
    public static RouteGroupBuilder MapShareLinkEndpoints(this RouteGroupBuilder api)
    {
        var mine = api.MapGroup("/me/share-links").WithTags("Share links").RequireRight(Rights.ExternalPlayer);
        mine.MapGet("/", ListOwn)
            .FolderScoped("the account's own links, the paths as they were given")
            .WithName("GetOwnShareLinks")
            .WithSummary("The links the signed-in account gave to external players that still work, newest first.")
            .WithDescription($"Pages of {ShareLinkStore.PageSize}: `before` is the `next` of the previous page.");
        mine.MapDelete("/{id:long}", RevokeOwn)
            .NotLibraryPaths()
            .WithName("RevokeOwnShareLink")
            .WithSummary("Revokes one of the account's links: the player gets 403 from now on.");

        var theirs = api.MapGroup("/access/users/{id:int}/share-links")
            .WithTags("Share links")
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers);
        theirs
            .MapGet("/", ListTheirs)
            .FolderScoped("an administrator's view of the account's links")
            .WithName("GetAccountShareLinks")
            .WithSummary("The links an account gave that still work (its administrators).");
        theirs
            .MapDelete("/", RevokeTheirs)
            .NotLibraryPaths()
            .WithName("RevokeAccountShareLinks")
            .WithSummary("Revokes every link an account gave (its administrators).");
        return api;
    }

    private static async Task<Results<Ok<ShareLinkPage>, NotFound>> ListOwn(
        ShareLinkStore links,
        CurrentAccess current,
        CancellationToken cancellationToken,
        long? before = null
    ) =>
        (await current.GetAsync()).User is { } user
            ? TypedResults.Ok(await links.ListAsync(user.Id, before, cancellationToken))
            : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> RevokeOwn(
        ShareLinkStore links,
        CurrentAccess current,
        long id,
        CancellationToken cancellationToken
    ) =>
        (await current.GetAsync()).User is { } user && await links.RevokeAsync(user.Id, id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static async Task<Results<Ok<ShareLinkPage>, NotFound, ForbidHttpResult>> ListTheirs(
        ShareLinkStore links,
        AccessService accounts,
        CurrentAccess current,
        int id,
        CancellationToken cancellationToken,
        long? before = null
    )
    {
        if (await ReachAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        return TypedResults.Ok(await links.ListAsync(id, before, cancellationToken));
    }

    private static async Task<Results<Ok<int>, NotFound, ForbidHttpResult>> RevokeTheirs(
        HttpContext context,
        ShareLinkStore links,
        AccessService accounts,
        CurrentAccess current,
        int id,
        CancellationToken cancellationToken
    )
    {
        if (await ReachAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        var revoked = await links.RevokeAllAsync(id, cancellationToken);
        context
            .RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(ShareLinkEndpoints))
            .LogSecurityWarning(
                "Share links: {Count} of account {Account} revoked by {Actor}",
                revoked,
                id,
                (await current.GetAsync()).User?.UserName
            );
        return TypedResults.Ok(revoked);
    }

    /// <summary>Null when the caller may manage the account's links; else 404 (not theirs to see) or 403.</summary>
    private static async Task<IResult?> ReachAsync(
        AccessService accounts,
        CurrentAccess current,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (await accounts.GetUserAsync(id, cancellationToken) is not { } target)
            return TypedResults.NotFound();
        if (state.Has(Rights.ManageUsers))
            return null;
        if (!AccessEndpoints.IsInTenant(target, state.TenantId))
            return TypedResults.NotFound();
        return AccessEndpoints.OwnedBy(target, state.TenantId) ? null : TypedResults.Forbid();
    }
}
