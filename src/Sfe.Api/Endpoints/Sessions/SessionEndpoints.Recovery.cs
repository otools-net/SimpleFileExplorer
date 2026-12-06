using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>Getting back into an account: the start link, a forgotten password asked for and completed.</summary>
public static partial class SessionEndpoints
{
    private static async Task<RedirectHttpResult> StartWithLinkAsync(
        [AsParameters] SessionServices services,
        FastSignIn fastSignIn,
        string? token = null,
        CancellationToken cancellationToken = default
    )
    {
        var (context, accounts, _, _, loggers) = services;
        var home = context.Request.PathBase.HasValue ? context.Request.PathBase.Value + "/" : "/";
        var logger = loggers.CreateLogger(typeof(SessionEndpoints));
        var address = context.Connection.RemoteIpAddress?.ToString();
        if (!LocalVisitor.IsOnThisComputer(context))
        {
            logger.LogSecurityWarning(
                "Fast sign-in refused from {Address}: only a browser on the server's own computer may use it",
                address
            );
            return TypedResults.Redirect(home);
        }

        if (await fastSignIn.RedeemAsync(token, cancellationToken) is not { Disabled: false } user)
        {
            logger.LogSecurityWarning(
                "Fast sign-in refused from {Address}: the link is used, expired or no longer valid",
                address
            );
            return TypedResults.Redirect(home);
        }

        await SfeSession.SignInAsync(context, user, null, persistent: false);
        context.Response.Cookies.Delete(SfeSession.GuestTenantCookieName(context.Request));
        await accounts.RecordSignInAsync(user.Id, cancellationToken);
        logger.LogSecurityWarning(
            "Fast sign-in: {User} signed in with the link of the browser SFE opened at start",
            user.UserName
        );
        return TypedResults.Redirect(home);
    }

    /// <summary>
    /// Makes a recovery code for a local server administrator, shown in the console only when it is new; the log
    /// hears of repeats and of other names at most once a minute (<see cref="RecoveryNotices"/>): anyone may ask.
    /// </summary>
    private static async Task<Ok<RecoveryRequested>> RequestRecoveryAsync(
        HttpContext context,
        AccountRecovery recovery,
        RecoveryNotices notices,
        RecoveryRequest request,
        CancellationToken cancellationToken
    )
    {
        var logger = context
            .RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(SessionEndpoints));
        var address = context.Connection.RemoteIpAddress?.ToString();
        if (await recovery.RequestAsync(request.UserName, cancellationToken) is { } pending)
        {
            if (pending.New)
            {
                notices.NewCode(pending.Code.UserName);
                RecoveryConsole.Show(pending.Code, address);
            }

            if (pending.New || notices.LogRepeat(pending.Code.UserName))
            {
                logger.LogSecurityWarning(
                    "Account recovery asked for {User} from {Address}: the code is shown in the console and kept in "
                        + "{File}",
                    pending.Code.UserName,
                    address,
                    recovery.FilePath
                );
            }
        }
        else if (notices.LogOther() is { } leftOut)
        {
            logger.LogSecurityWarning(
                "Account recovery asked for {User} from {Address}: not a local server administrator, no code made "
                    + "({LeftOut} more such asks left out of the log since the last one)",
                request.UserName,
                address,
                leftOut
            );
        }

        // The same answer for every name: it doesn't tell which accounts exist.
        return TypedResults.Ok(new RecoveryRequested((int)AccountRecovery.Lifetime.TotalMinutes));
    }

    private static async Task<Results<Ok<SessionInfo>, ValidationProblem>> CompleteRecoveryAsync(
        HttpContext context,
        AccountRecovery recovery,
        SignInThrottle throttle,
        RecoveryCompletion input,
        CancellationToken cancellationToken
    )
    {
        var result = await recovery.CompleteAsync(input.UserName, input.Code, input.Password, cancellationToken);
        if (result.Status != AccessStatus.Ok)
        {
            return TypedResults.ValidationProblem(
                result.Errors
                    ?? new Dictionary<string, string[]>
                    {
                        ["code"] = [result.Problem ?? "The account cannot be recovered."],
                    }
            );
        }

        throttle.Succeeded(input.UserName, AddressKeys.Of(context));
        // Whoever reads the server's console runs the server: its recovery turns the second step off too (5.3b), and
        // removes the account's passkeys, which answer it as well.
        if (
            await context
                .RequestServices.GetRequiredService<SecondStepWays>()
                .ResetAsync(result.Value!.Id, cancellationToken)
        )
        {
            context
                .RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(SessionEndpoints))
                .LogSecurityWarning(
                    "Second step: {User}'s turned off by the account's recovery",
                    result.Value.UserName
                );
        }
        await SfeSession.SignInAsync(context, result.Value!, context.User.TenantId(), input.Remember);
        context.Response.Cookies.Delete(SfeSession.GuestTenantCookieName(context.Request));
        return TypedResults.Ok(await DescribeAsync(context));
    }
}
