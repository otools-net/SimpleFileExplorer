using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// Password resets by e-mail (plan 3.2): <c>POST session/password-reset</c> answers the same, as fast, for every name
/// (the work runs after the answer: <see cref="PasswordResetRequests"/>), and <c>…/complete</c> sets the new password
/// with the code mailed. A reset unlocks the account and ends its sessions, but doesn't sign in: the next sign-in
/// still asks for the second step (plan D4). Wrong codes count as wrong sign-ins. The console recovery keeps its own
/// routes (<c>session/recovery</c>). Session-only, as the whole <c>session</c> group.
/// </summary>
public static class PasswordResetEndpoints
{
    private static readonly string RequestDescription = $"""
        When the server sends e-mail and `Sfe:Mail:ResetFor` allows the account, a code is mailed to the account's
        confirmed address; it works once, for {MailResets.Lifetime.TotalMinutes:0} minutes, and stops working if the
        password changes meanwhile. Asking again mails the same code, at most once a minute and
        {PasswordResetLimits.PerHour} times an hour. The answer is the same whatever the name, so it doesn't tell
        which accounts exist or have an address.
        """;

    internal static void Map(RouteGroupBuilder session)
    {
        session
            .MapPost("/password-reset", RequestAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("RequestPasswordReset")
            .WithSummary("Asks for a code by e-mail to reset an account's forgotten password.")
            .WithDescription(RequestDescription);

        session
            .MapPost("/password-reset/complete", CompleteAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("CompletePasswordReset")
            .WithSummary("Sets a new password with the code mailed, unlocks the account and ends its sessions.")
            .WithDescription(
                "Doesn't sign in: sign in with the new password next (the second step, if the account has one, is "
                    + "asked then). The account's address is told."
            );
    }

    private static Ok<PasswordResetRequested> RequestAsync(
        HttpContext context,
        PasswordResetRequests requests,
        PasswordResetRequest request
    )
    {
        _ = requests.AskAsync(request.UserName, context.Connection.RemoteIpAddress?.ToString());
        return TypedResults.Ok(new PasswordResetRequested((int)MailResets.Lifetime.TotalMinutes));
    }

    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> CompleteAsync(
        HttpContext context,
        MailResets resets,
        SignInThrottle throttle,
        PasswordResetCompletion input,
        CancellationToken cancellationToken
    )
    {
        var name = input.UserName?.Trim();
        var caller = AddressKeys.Of(context);
        if (throttle.LockedUntil(name, caller) is not null)
        {
            return TypedResults.Problem(
                "Too many failed attempts: try again in a few minutes.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        var result = await resets.CompleteAsync(name, input.Code, input.Password, cancellationToken);
        if (result.Status != AccessStatus.Ok)
        {
            var errors = result.Errors ?? new Dictionary<string, string[]> { ["code"] = [result.Problem ?? ""] };
            if (errors.ContainsKey("code"))
                throttle.Failed(name, caller);
            return TypedResults.ValidationProblem(errors);
        }

        throttle.Succeeded(name, caller);
        var account = result.Value!;
        await context
            .RequestServices.GetRequiredService<SessionRows>()
            .EndAllAsync(account.Id, null, cancellationToken);
        if (account is { Email: { } address, EmailConfirmed: not null })
        {
            context
                .RequestServices.GetRequiredService<MailQueue>()
                .Enqueue(AccountEmailNotices.PasswordResetDone(address, account));
        }
        return TypedResults.NoContent();
    }
}
