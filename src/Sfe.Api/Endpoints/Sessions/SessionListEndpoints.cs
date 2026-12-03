using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.SigningIn;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// The sessions of an account listed and ended one by one (audit B6, plan 5.2b, <see cref="SessionRows"/>): one's own
/// (right <c>account.sessions</c>), another account's by its administrators under the rule of passwords. Session-only:
/// a token never reaches them.
/// </summary>
public static class SessionListEndpoints
{
    /// <summary>Maps the session list routes (<c>/me/sessions</c>…).</summary>
    public static RouteGroupBuilder MapSessionListEndpoints(this RouteGroupBuilder api)
    {
        var mine = api.MapGroup("/me/sessions").WithTags("Session").RequireRight(Rights.OwnSessions).SessionOnly();
        mine.MapGet("/", ListOwnAsync)
            .WithName("GetOwnSessions")
            .WithSummary("The signed-in account's sessions, the last used first (`current`: this one).");
        mine.MapGet("/new-sign-ins", NewSignInsAsync)
            .WithName("GetNewSignIns")
            .WithSummary(
                "The account's sessions of the last two weeks signed in from an address its others never used (not "
                    + "this one): the client tells them once per browser."
            );
        mine.MapDelete("/{sessionId}", EndOwnAsync)
            .WithName("EndOwnSession")
            .WithSummary("Ends one of the account's sessions: that browser must sign in again.");

        var theirs = api.MapGroup("/access/users/{id:int}/sessions")
            .WithTags("Session")
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .SessionOnly();
        theirs.MapGet("/", ListTheirsAsync).WithName("GetAccountSessions").WithSummary("An account's sessions.");
        theirs
            .MapDelete("/{sessionId}", EndTheirsAsync)
            .WithName("EndAccountSession")
            .WithSummary("Ends one session of an account (its administrators).");
        return api;
    }

    private static async Task<Ok<IReadOnlyList<SessionView>>> ListOwnAsync(
        HttpContext context,
        SessionStore store,
        CurrentAccess current,
        CancellationToken cancellationToken
    ) => TypedResults.Ok(await ViewsAsync(context, store, (await current.GetAsync()).User!.Id, cancellationToken));

    /// <summary>How long a sign-in from a new address is told.</summary>
    public static readonly TimeSpan NewSignInsTold = TimeSpan.FromDays(14);

    private static async Task<Ok<IReadOnlyList<SessionInfoRow>>> NewSignInsAsync(
        HttpContext context,
        SessionStore store,
        CurrentAccess current,
        CancellationToken cancellationToken
    ) =>
        TypedResults.Ok(
            await store.NewAddressesAsync(
                (await current.GetAsync()).User!.Id,
                context.User.SessionId(),
                NewSignInsTold,
                cancellationToken
            )
        );

    private static async Task<Results<NoContent, NotFound>> EndOwnAsync(
        HttpContext context,
        SessionRows rows,
        CurrentAccess current,
        string sessionId,
        CancellationToken cancellationToken
    )
    {
        var user = (await current.GetAsync()).User!;
        if (!await rows.EndAsync(user.Id, sessionId, cancellationToken))
            return TypedResults.NotFound();
        Logger(context).LogSecurityWarning("Session ended: {User} ended one of its sessions", user.UserName);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<IReadOnlyList<SessionView>>, NotFound, ForbidHttpResult>> ListTheirsAsync(
        [AsParameters] AccountSessionServices services,
        SessionStore store,
        int id,
        CancellationToken cancellationToken
    )
    {
        var (context, accounts, current) = services;
        if (await AccountReach.CheckAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        return TypedResults.Ok(await ViewsAsync(context, store, id, cancellationToken));
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> EndTheirsAsync(
        [AsParameters] AccountSessionServices services,
        SessionRows rows,
        int id,
        string sessionId,
        CancellationToken cancellationToken
    )
    {
        var (context, accounts, current) = services;
        if (await AccountReach.CheckAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        if (!await rows.EndAsync(id, sessionId, cancellationToken))
            return TypedResults.NotFound();
        Logger(context)
            .LogSecurityWarning(
                "Session ended: one session of account {Account} ended by {Actor}",
                id,
                (await current.GetAsync()).User?.UserName
            );
        return TypedResults.NoContent();
    }

    private static async Task<IReadOnlyList<SessionView>> ViewsAsync(
        HttpContext context,
        SessionStore store,
        int userId,
        CancellationToken cancellationToken
    )
    {
        var mine = context.User.UserId() == userId ? context.User.SessionId() : null;
        return
        [
            .. (await store.ListAsync(userId, cancellationToken)).Select(s => new SessionView(
                s.Id,
                s.Created,
                s.LastUsed,
                s.Address,
                s.Browser,
                s.Id == mine
            )),
        ];
    }

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SessionListEndpoints));
}
