using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Mail;
using Answer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Ok<Otools.Net.Sfe.Api.Endpoints.MyAccount.OwnEmailStatus>,
    Microsoft.AspNetCore.Http.HttpResults.ValidationProblem,
    Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult
>;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// My account › E-mail (plan 2.3): an account gives its own address with its password typed again, the address waits
/// apart (<see cref="EmailConfirmations"/>) until the code mailed to it is typed back, then replaces the account's
/// (the old one is told). Removing it asks for the password too. Right <c>account.password</c> (one's own sign-in
/// details), session-only, local accounts only; wrong passwords and codes count as wrong sign-ins.
/// </summary>
public static class OwnEmailEndpoints
{
    /// <summary>The name wrong passwords and codes are counted under (no account name holds a control character).
    /// </summary>
    private const string ThrottleSuffix = "\u0001email";

    /// <summary>Maps the own email routes (<c>/me/email</c>…).</summary>
    public static RouteGroupBuilder MapOwnEmailEndpoints(this RouteGroupBuilder api)
    {
        var mine = api.MapGroup("/me/email").WithTags("Session").RequireRight(Rights.OwnPassword).SessionOnly();
        mine.MapGet("/", StatusAsync).WithName("GetOwnEmail").WithSummary("The account's e-mail address.");
        mine.MapPost("/", BeginAsync)
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("BeginOwnEmail")
            .WithSummary("Mails a code to a new address for the account, with its password typed again.")
            .WithDescription(
                "The address replaces the account's once the code is typed back (`me/email/confirm`, 15 minutes); "
                    + "one code a minute at most."
            );
        mine.MapPost("/confirm", ConfirmAsync)
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("ConfirmOwnEmail")
            .WithSummary("Makes the address waiting the account's, with the code mailed to it.");
        mine.MapDelete("/", RemoveAsync)
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("RemoveOwnEmail")
            .WithSummary("Removes the account's address (and one waiting), with its password typed again.");
        return api;
    }

    private static async Task<Ok<OwnEmailStatus>> StatusAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var user = (await context.RequestServices.GetRequiredService<CurrentAccess>().GetAsync()).User!;
        return TypedResults.Ok(await StatusOfAsync(context, user, cancellationToken));
    }

    private static async Task<Answer> BeginAsync(
        HttpContext context,
        EmailConfirmations confirmations,
        OwnEmailInput input,
        CancellationToken cancellationToken
    )
    {
        var user = (await context.RequestServices.GetRequiredService<CurrentAccess>().GetAsync()).User!;
        if (Refusal(context, user) is { } refused)
            return refused;
        if (string.IsNullOrWhiteSpace(input.Email))
            return Invalid("email", "Type the new address.");
        if (AccountEmails.Error(input.Email) is { } emailError)
            return Invalid("email", emailError);
        if (await WrongPasswordAsync(context, user, input.Password, cancellationToken) is { } wrong)
            return wrong;

        var accounts = context.RequestServices.GetRequiredService<AccessService>();
        var account = (await accounts.GetUserAsync(user.Id, cancellationToken))!;
        if (string.Equals(account.Email, input.Email.Trim(), StringComparison.OrdinalIgnoreCase))
            return Invalid("email", "This is already your address.");
        switch (confirmations.Begin(account, input.Email))
        {
            case EmailBegin.TooSoon:
                return Problem("A code was sent less than a minute ago. Wait a minute before you ask for another one.");
            case EmailBegin.NotSent:
                return Problem("This server can't send e-mail now. Ask its administrator.");
        }
        Logger(context)
            .LogSecurityWarning("E-mail address: {User} asked for a code to confirm a new one", user.UserName);
        return TypedResults.Ok(await StatusOfAsync(context, user, cancellationToken));
    }

    private static async Task<Answer> ConfirmAsync(
        HttpContext context,
        EmailConfirmations confirmations,
        OwnEmailCode input,
        CancellationToken cancellationToken
    )
    {
        var user = (await context.RequestServices.GetRequiredService<CurrentAccess>().GetAsync()).User!;
        if (Refusal(context, user) is { } refused)
            return refused;
        var throttle = context.RequestServices.GetRequiredService<SignInThrottle>();
        if (confirmations.Confirm(user.Id, input.Code) is not { } address)
        {
            return throttle.Failed(user.UserName + ThrottleSuffix, AddressKeys.Of(context)) is null
                ? (Answer)Invalid(
                    "code",
                    "This code is wrong or has expired. Type the code from the message, or ask for a new code."
                )
                : TooMany();
        }

        throttle.Succeeded(user.UserName + ThrottleSuffix, AddressKeys.Of(context));
        await SetAsync(context, user, address, cancellationToken);
        return TypedResults.Ok(await StatusOfAsync(context, user, cancellationToken));
    }

    private static async Task<Answer> RemoveAsync(
        HttpContext context,
        EmailConfirmations confirmations,
        [FromBody] OwnEmailRemoval input,
        CancellationToken cancellationToken
    )
    {
        var user = (await context.RequestServices.GetRequiredService<CurrentAccess>().GetAsync()).User!;
        if (Refusal(context, user) is { } refused)
            return refused;
        if (await WrongPasswordAsync(context, user, input.Password, cancellationToken) is { } wrong)
            return wrong;
        confirmations.Cancel(user.Id);
        await SetAsync(context, user, null, cancellationToken);
        return TypedResults.Ok(await StatusOfAsync(context, user, cancellationToken));
    }

    /// <summary>Gives the account <paramref name="address"/> (or none), with its security line and notice.</summary>
    private static async Task SetAsync(
        HttpContext context,
        SessionUser user,
        string? address,
        CancellationToken cancellationToken
    )
    {
        var accounts = context.RequestServices.GetRequiredService<AccessService>();
        if (await accounts.SetOwnEmailAsync(user.Id, address, cancellationToken) is not { } before)
            return;
        var after = (await accounts.GetUserAsync(user.Id, cancellationToken))!;
        AccountEmailChanges.Report(context, before, after, user.UserName, byAdministrator: false);
    }

    private static async Task<OwnEmailStatus> StatusOfAsync(
        HttpContext context,
        SessionUser user,
        CancellationToken cancellationToken
    )
    {
        var services = context.RequestServices;
        var account = await services.GetRequiredService<AccessService>().GetUserAsync(user.Id, cancellationToken);
        var pending = services.GetRequiredService<EmailConfirmations>().PendingOf(user.Id);
        return new OwnEmailStatus(
            account?.Email,
            pending?.Address,
            pending?.Expires,
            user.IsLocal,
            services.GetRequiredService<MailSending>().IsOn
        );
    }

    /// <summary>Why the account can't change its address now: a directory's account, or too many wrong tries.</summary>
    private static ProblemHttpResult? Refusal(HttpContext context, SessionUser user)
    {
        if (!user.IsLocal)
            return Problem("Your account comes from a sign-in directory, so an administrator sets its e-mail address.");
        var throttle = context.RequestServices.GetRequiredService<SignInThrottle>();
        return throttle.LockedUntil(user.UserName + ThrottleSuffix, AddressKeys.Of(context)) is null ? null : TooMany();
    }

    /// <summary>The answer to a wrong current password (counted as a wrong sign-in); null when it is right.</summary>
    private static async Task<Answer?> WrongPasswordAsync(
        HttpContext context,
        SessionUser user,
        string? password,
        CancellationToken cancellationToken
    )
    {
        var accounts = context.RequestServices.GetRequiredService<AccessService>();
        if (await accounts.IsPasswordAsync(user.Id, password, cancellationToken))
            return null;
        Logger(context).LogSecurityWarning("E-mail address: wrong password typed again by {User}", user.UserName);
        var throttle = context.RequestServices.GetRequiredService<SignInThrottle>();
        return throttle.Failed(user.UserName + ThrottleSuffix, AddressKeys.Of(context)) is null
            ? (Answer)Invalid("password", "This is not the current password.")
            : TooMany();
    }

    private static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private static ProblemHttpResult Problem(string message) =>
        TypedResults.Problem(message, statusCode: StatusCodes.Status409Conflict);

    private static ProblemHttpResult TooMany() =>
        TypedResults.Problem(
            "Too many failed attempts: try again in a few minutes.",
            statusCode: StatusCodes.Status400BadRequest
        );

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(OwnEmailEndpoints));
}
