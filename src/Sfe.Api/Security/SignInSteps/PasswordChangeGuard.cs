using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// A new password asked by an administrator (plan 4.1, <see cref="UserInput.AskPasswordChange"/>): until the account
/// changes it, its signed-in session reaches only the session's routes (<c>PUT session/password</c> among them), the
/// configuration and the help; every other API route answers 403 <c>password-change-required</c>, and the client opens
/// the page that changes it. Access tokens are not concerned (as for the second step: decision D3 of the plan).
/// </summary>
public sealed class PasswordChangeGuard(RequestDelegate next)
{
    /// <summary>The routes such an account still reaches, under the API's base.</summary>
    private static readonly PathString[] Open =
    [
        ApiRoutes.Base + "/session",
        ApiRoutes.Base + "/config",
        ApiRoutes.Base + "/help",
        // Public shares never act as the visitor's account.
        ApiRoutes.SharedRoutes,
    ];

    /// <summary>Refuses the request with 403 when its account must change its password first.</summary>
    public async Task InvokeAsync(HttpContext context, AccessService accounts)
    {
        if (
            context.User.UserId() is { } userId
            && context.User.SessionId() is not null
            && context.Request.Path.StartsWithSegments(ApiRoutes.Base)
            && !Open.Any(path => context.Request.Path.StartsWithSegments(path))
            // The update page acts with the setup code, and answers before the update (whose schema may be older).
            && !ApiRoutes.IsMigration(context.Request.Path)
            && await accounts.GetSessionUserAsync(userId, context.RequestAborted) is { PasswordChangeRequired: true }
        )
        {
            await TypedResults
                .Problem(
                    "An administrator asked you to choose a new password: change it first.",
                    statusCode: StatusCodes.Status403Forbidden,
                    type: ProblemTypes.PasswordChangeRequired
                )
                .ExecuteAsync(context);
            return;
        }
        await next(context);
    }
}
