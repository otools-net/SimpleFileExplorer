using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// The public shares of a space, for those who manage them (<c>shares.manage</c>): listed and ended, whoever made them.
/// Server administrators may list every space's at once.
/// </summary>
public static class PublicShareAdminEndpoints
{
    private const string ListDescription = """
        The shares of the current space, ended and expired ones too until they are removed, without their links; a
        file or folder that the caller doesn't see is left out. `allSpaces=true` lists every space's (server
        administrators only). Pages of 50: `before` is the `next` of the previous page.
        """;

    /// <summary>Maps the administrators' routes of public shares (<c>/access/shares</c>).</summary>
    public static RouteGroupBuilder MapPublicShareAdminEndpoints(this RouteGroupBuilder api)
    {
        var shares = api.MapGroup("/access/shares").WithTags("Public shares").RequireRight(Rights.ManageShares);
        shares
            .MapGet("/", ListAsync)
            .FolderScoped("only the shares of files and folders the caller sees")
            .WithName("GetSpacePublicShares")
            .WithSummary("The public shares of the space, newest first.")
            .WithDescription(ListDescription);
        shares
            .MapDelete("/{id:long}", EndAsync)
            .NotLibraryPaths()
            .WithName("EndSpacePublicShare")
            .WithSummary("Ends a public share of the space, whoever made it.");
        return api;
    }

    private static async Task<Results<Ok<PublicSharePage>, ForbidHttpResult>> ListAsync(
        [AsParameters] PublicShareServices services,
        LibraryPaths paths,
        CancellationToken cancellationToken,
        long? before = null,
        bool allSpaces = false
    )
    {
        var state = await services.Current.GetAsync();
        if (allSpaces && state.User is not { IsServerAdmin: true })
            return TypedResults.Forbid();
        var page = await services.Queries.ListSpaceAsync(allSpaces ? null : state.TenantId, before, cancellationToken);
        var seen = page.Shares.Where(share => share.TenantId != state.TenantId || Sees(state, paths, share)).ToList();
        return TypedResults.Ok(
            await PublicShareEndpoints.NamedAsync(services, page with { Shares = seen }, cancellationToken)
        );
    }

    private static async Task<Results<NoContent, NotFound>> EndAsync(
        [AsParameters] PublicShareServices services,
        ILoggerFactory loggers,
        long id,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var everySpace = state.User is { IsServerAdmin: true };
        if (!await services.Store.EndInSpaceAsync(everySpace ? null : state.TenantId, id, cancellationToken))
            return TypedResults.NotFound();
        loggers
            .CreateLogger(typeof(PublicShareAdminEndpoints))
            .LogSecurityWarning("Public shares: share #{Id} ended by {Actor}", id, state.User?.UserName);
        return TypedResults.NoContent();
    }

    /// <summary>The caller sees the share's file or folder; a share of items shows no path.</summary>
    private static bool Sees(AccessState state, LibraryPaths paths, PublicShareInfo share) =>
        share.Path is not { } path || state.Sees(paths, path);
}
