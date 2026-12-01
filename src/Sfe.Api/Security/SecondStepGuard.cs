using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Api.Security;

/// <summary>
/// <c>Sfe:Security:RequireSecondStep</c> (plan 5.3d): a signed-in account it concerns that hasn't turned its second step
/// on reaches only what turns it on (the session, the configuration, the help, its second step's routes); every other
/// API route answers 403 <c>second-step-required</c>, and the client opens the page that sets it up. Access tokens
/// are not concerned (decision D3). Checked from memory (<see cref="SecondSteps.IsOnAsync"/> keeps the answers).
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
    ];

    public async Task InvokeAsync(
        HttpContext context,
        IOptionsMonitor<SecurityOptions> security,
        SecondSteps steps,
        AccessService accounts
    )
    {
        var requirement = security.CurrentValue.RequireSecondStep;
        if (
            requirement != SecondStepRequirement.None
            && context.User.UserId() is { } userId
            && context.User.SessionId() is not null
            && context.Request.Path.StartsWithSegments(ApiRoutes.Base)
            && !Open.Any(path => context.Request.Path.StartsWithSegments(path))
            && await IsMissingAsync(requirement, userId, steps, accounts, context.RequestAborted)
        )
        {
            await TypedResults
                .Problem(
                    "This server asks for a second step at sign-in: turn yours on first (My account › Password).",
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
        SecondSteps steps,
        AccessService accounts,
        CancellationToken cancellationToken
    )
    {
        if (await steps.IsOnAsync(userId, cancellationToken))
            return false;
        var user = await accounts.GetSessionUserAsync(userId, cancellationToken);
        if (user is not { IsLocal: true })
            return false;
        return requirement == SecondStepRequirement.Everyone
            || await accounts.IsAdministratorAsync(userId, cancellationToken);
    }
}
