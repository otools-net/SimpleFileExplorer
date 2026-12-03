using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// Sign out everywhere (audit B6): every session of an account ends at once, as a new password would
/// (<see cref="AccessService.EndSessionsAsync"/>: a new stamp). Mapped with the session routes (one's own) and the
/// accounts' (an administrator's, under the rule of passwords). Access tokens stay.
/// </summary>
internal static class SignOutEverywhereEndpoints
{
    /// <summary><c>POST session/sign-out-everywhere</c>: the caller's other sessions; this one is renewed.</summary>
    public static async Task<Results<Ok<SessionInfo>, NotFound>> SignOutOwnAsync(
        HttpContext context,
        AccessService accounts,
        CurrentAccess current,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (!await accounts.EndSessionsAsync(state.User!.Id, cancellationToken))
            return TypedResults.NotFound();
        await Rows(context).EndAllAsync(state.User.Id, context.User.SessionId(), cancellationToken);
        Logger(context)
            .LogSecurityWarning(
                "Sign out everywhere: {User} ended its other sessions from {Address}",
                state.User.UserName,
                context.Connection.RemoteIpAddress?.ToString()
            );
        await RenewAsync(context, accounts, state, cancellationToken);
        return TypedResults.Ok(await SessionEndpoints.DescribeAsync(context));
    }

    /// <summary>
    /// <c>POST access/users/{id}/sign-out</c>: another account's sessions. A space's administrator reaches only an
    /// account of that space alone (as for its password); the caller's own session is renewed when it is theirs.
    /// </summary>
    public static async Task<Results<NoContent, NotFound, ForbidHttpResult>> SignOutUserAsync(
        HttpContext context,
        AccessService accounts,
        CurrentAccess current,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (await AccountReach.CheckAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        var target = (await accounts.GetUserAsync(id, cancellationToken))!;

        await accounts.EndSessionsAsync(id, cancellationToken);
        var kept = state.User?.Id == id ? context.User.SessionId() : null;
        await Rows(context).EndAllAsync(id, kept, cancellationToken);
        Logger(context)
            .LogSecurityWarning(
                "Sign out everywhere: {User} was signed out of every session by {Actor}",
                target.UserName,
                state.User?.UserName
            );
        if (state.User?.Id == id)
            await RenewAsync(context, accounts, state, cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>The new stamp ended the caller's session too: signed in again.</summary>
    private static async Task RenewAsync(
        HttpContext context,
        AccessService accounts,
        AccessState state,
        CancellationToken cancellationToken
    )
    {
        var user = (await accounts.GetSessionUserAsync(state.User!.Id, cancellationToken))!;
        await SfeSession.RenewAsync(context, user, state.TenantId);
    }

    private static SessionRows Rows(HttpContext context) => context.RequestServices.GetRequiredService<SessionRows>();

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SignOutEverywhereEndpoints));
}
