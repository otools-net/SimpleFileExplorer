using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// <c>Sfe:Security:RequireSecondStep</c> (plan 5.3d), or an administrator who reset the account's second step and asked
/// for a new one (account-recovery plan 4.3): a signed-in account concerned that hasn't turned its second step on
/// reaches only what turns it on (the session, the configuration, the help, its second step's routes); every other API
/// route answers 403 <c>second-step-required</c>, and the client opens the page that sets it up. Access tokens are not
/// concerned (decision D3), nor sessions opened by single sign-on or a proxy's header. Checked from memory
/// (<see cref="SecondStepWays.IsOnAsync"/>: a code or a passkey, and the session's account).
/// </summary>
public sealed class SecondStepGuard(RequestDelegate next)
{
    /// <summary>The routes such an account still reaches, under the API's base.</summary>
    private static readonly PathString[] Open =
    [
        ApiRoutes.Base + "/session",
        ApiRoutes.Base + "/config",
        ApiRoutes.Base + "/help",
        ApiRoutes.Base + "/me/second-step",
        // A passkey answers the second step too.
        ApiRoutes.Base + "/me/passkeys",
        // Public shares never act as the visitor's account.
        ApiRoutes.SharedRoutes,
    ];

    /// <summary>Refuses the request with 403 when its account must turn its second step on first.</summary>
    public async Task InvokeAsync(
        HttpContext context,
        IOptionsMonitor<SecurityOptions> security,
        SecondStepWays steps,
        AccessService accounts
    )
    {
        var requirement = security.CurrentValue.RequireSecondStep;
        if (
            context.User.UserId() is { } userId
            && context.User.SessionId() is not null
            // The provider's sign-in asked for its own second step (agents/docs/features/single-sign-on.md §5).
            && !context.User.IsSingleSignOn()
            // As the proxy's own sign-in (agents/docs/features/proxy-sign-in.md).
            && context.User.ProxyKey() is null
            && context.Request.Path.StartsWithSegments(ApiRoutes.Base)
            && !Open.Any(path => context.Request.Path.StartsWithSegments(path))
            // The update page acts with the setup code, and answers before the update: the tables read here may not
            // exist yet (Passkeys, after 2.0.0).
            && !ApiRoutes.IsMigration(context.Request.Path)
            && await IsMissingAsync(requirement, userId, steps, accounts, context.RequestAborted)
        )
        {
            await TypedResults
                .Problem(
                    "A second step at sign-in is required for this account: turn yours on first "
                        + "(My account › Second step at sign-in).",
                    statusCode: StatusCodes.Status403Forbidden,
                    type: ProblemTypes.SecondStepRequired
                )
                .ExecuteAsync(context);
            return;
        }
        await next(context);
    }

    private static async Task<bool> IsMissingAsync(
        SecondStepRequirement requirement,
        int userId,
        SecondStepWays steps,
        AccessService accounts,
        CancellationToken cancellationToken
    )
    {
        if (await steps.IsOnAsync(userId, cancellationToken))
            return false;
        var user = await accounts.GetSessionUserAsync(userId, cancellationToken);
        if (user is not { IsLocal: true })
            return false;
        if (user.SecondStepAsked)
            return true;
        if (requirement == SecondStepRequirement.None)
            return false;
        return requirement == SecondStepRequirement.Everyone
            || await accounts.IsAdministratorAsync(userId, cancellationToken);
    }
}
