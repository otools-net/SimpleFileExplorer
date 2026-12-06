using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// The second step at sign-in (audit B3, plan 5.3b): <c>POST session/second-step</c> finishes a sign-in whose password
/// was right; one's own set up, confirmed and turned off on My account (<c>account.password</c>, as the password);
/// an administrator turns another account's off (the rule of passwords). Access tokens and the fast sign-in link
/// don't ask for it (decision D3). Every route is session-only.
/// </summary>
public static class SecondStepEndpoints
{
    /// <summary>
    /// The name a second step's wrong codes are counted under (no account name holds a control character).
    /// </summary>
    private const string ThrottleSuffix = "\u0001second-step";

    /// <summary>The name an account's wrong second steps are counted under.</summary>
    internal static string ThrottleNameOf(SessionUser user) => user.UserName + ThrottleSuffix;

    /// <summary>Who a second step's failures are counted for: the known browser, else the address.</summary>
    internal static string CallerOf(HttpContext context, SecondStepTicket ticket) =>
        ticket.Device is { } device ? KnownDevices.ThrottleKey(device) : AddressKeys.Of(context);

    /// <summary>
    /// A sign-in's ticket and its account, when the ticket is genuine, in time, and its account enabled with the same
    /// password; null otherwise.
    /// </summary>
    internal static async Task<(SecondStepTicket Ticket, SessionUser User)?> ReadTicketAsync(
        HttpContext context,
        SecondStepTickets tickets,
        string? text
    )
    {
        var accounts = context.RequestServices.GetRequiredService<AccessService>();
        if (
            tickets.Read(text) is not { } ticket
            || await accounts.GetSessionUserAsync(ticket.UserId, context.RequestAborted) is not { Disabled: false } user
            || user.SecurityStamp != ticket.Stamp
        )
        {
            return null;
        }
        return (ticket, user);
    }

    /// <summary>The answer to a ticket that is no longer good.</summary>
    internal static ProblemHttpResult ExpiredTicket() =>
        TypedResults.Problem(
            "This sign-in has expired: enter your name and password again.",
            statusCode: StatusCodes.Status400BadRequest
        );

    /// <summary>Maps the second step routes (<c>/session/second-step</c>…).</summary>
    public static RouteGroupBuilder MapSecondStepEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/session/second-step", CompleteAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .SessionOnly()
            .WithTags("Session")
            .WithName("CompleteSecondStep")
            .WithSummary("Finishes a sign-in whose password was right with the code of the account's second step.")
            .WithDescription(
                "`ticket` is the `secondStep` of the sign-in's answer (5 minutes); `code` is the authenticator's, or "
                    + "one of the recovery codes. Wrong codes are counted as wrong passwords."
            );

        var mine = api.MapGroup("/me/second-step").WithTags("Session").RequireRight(Rights.OwnPassword).SessionOnly();
        mine.MapGet("/", StatusAsync)
            .WithName("GetOwnSecondStep")
            .WithSummary("Whether the account's second step is on.");
        mine.MapPost("/", BeginAsync)
            .WithName("BeginOwnSecondStep")
            .WithSummary(
                "Starts setting up a second step: its secret, as text and as an otpauth address for a QR code."
            );
        mine.MapPost("/confirm", ConfirmAsync)
            .WithName("ConfirmOwnSecondStep")
            .WithSummary("Turns it on with a code of the app; answers ten recovery codes, shown once.");
        mine.MapPost("/off", TurnOffOwnAsync)
            .WithName("TurnOffOwnSecondStep")
            .WithSummary("Turns it off, with the password and a code (or a recovery code).");

        api.MapDelete("/access/users/{id:int}/second-step", TurnOffTheirsAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .SessionOnly()
            .WithTags("Session")
            .WithName("TurnOffAccountSecondStep")
            .WithSummary("Turns an account's second step off (its administrators): the way back of a lost phone.")
            .WithDescription(
                "`askNew=true`: the account must set up a new one at its next sign-in (403 `second-step-required` "
                    + "until then), even if it had none. The account's confirmed address is told."
            );
        return api;
    }

    private static async Task<Results<Ok<SessionInfo>, ProblemHttpResult>> CompleteAsync(
        HttpContext context,
        SecondStepTickets tickets,
        SecondSteps steps,
        SecondStepInput input,
        CancellationToken cancellationToken
    )
    {
        var throttle = context.RequestServices.GetRequiredService<SignInThrottle>();
        if (await ReadTicketAsync(context, tickets, input.Ticket) is not var (ticket, user))
            return ExpiredTicket();

        var name = ThrottleNameOf(user);
        var caller = CallerOf(context, ticket);
        if (throttle.LockedUntil(name, caller) is not null)
            return TooMany();
        var check = await steps.CheckAsync(user.Id, input.Code, cancellationToken);
        if (check == SecondStepCheck.Wrong)
        {
            Logger(context)
                .LogSecurityWarning(
                    "Sign-in refused for {User} from {Address}: wrong code of the second step",
                    user.UserName,
                    context.Connection.RemoteIpAddress?.ToString()
                );
            return throttle.Failed(name, caller) is null
                ? TypedResults.Problem("Wrong code.", statusCode: StatusCodes.Status400BadRequest)
                : TooMany();
        }

        throttle.Succeeded(name, caller);
        if (check == SecondStepCheck.RecoveryCode)
        {
            Logger(context)
                .LogSecurityWarning(
                    "Second step: {User} signed in with a recovery code from {Address}; {Left} left",
                    user.UserName,
                    context.Connection.RemoteIpAddress?.ToString(),
                    await steps.RecoveryCodesLeftAsync(user.Id, cancellationToken)
                );
        }
        return TypedResults.Ok(
            await SignInCompletion.CompleteAsync(context, user, ticket.Remember, ticket.Device, ticket.PasswordWeak)
        );
    }

    private static async Task<Ok<SecondStepStatus>> StatusAsync(
        SecondSteps steps,
        CurrentAccess current,
        CancellationToken cancellationToken
    )
    {
        var user = (await current.GetAsync()).User!;
        var on = await steps.IsOnAsync(user.Id, cancellationToken);
        return TypedResults.Ok(
            new SecondStepStatus(on, on ? await steps.RecoveryCodesLeftAsync(user.Id, cancellationToken) : null)
        );
    }

    private static async Task<Results<Ok<SecondStepSetup>, Conflict>> BeginAsync(
        SecondSteps steps,
        CurrentAccess current,
        CancellationToken cancellationToken
    )
    {
        var user = (await current.GetAsync()).User!;
        return await steps.BeginAsync(user.Id, user.UserName, cancellationToken) is { } setup
            ? TypedResults.Ok(setup)
            : TypedResults.Conflict();
    }

    private static async Task<Results<Ok<SecondStepConfirmed>, ValidationProblem>> ConfirmAsync(
        HttpContext context,
        SecondSteps steps,
        CurrentAccess current,
        SecondStepCode input,
        CancellationToken cancellationToken
    )
    {
        var user = (await current.GetAsync()).User!;
        if (await steps.ConfirmAsync(user.Id, input.Code, cancellationToken) is not { } codes)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["code"] = [WrongCode] });
        await context
            .RequestServices.GetRequiredService<AccessService>()
            .SetSecondStepAskedAsync(user.Id, false, cancellationToken);
        Logger(context).LogSecurityWarning("Second step: {User} turned theirs on", user.UserName);
        return TypedResults.Ok(new SecondStepConfirmed(codes));
    }

    private static async Task<Results<NoContent, ValidationProblem>> TurnOffOwnAsync(
        HttpContext context,
        SecondSteps steps,
        CurrentAccess current,
        SecondStepOff input,
        CancellationToken cancellationToken
    )
    {
        var user = (await current.GetAsync()).User!;
        var accounts = context.RequestServices.GetRequiredService<AccessService>();
        if (!await accounts.IsPasswordAsync(user.Id, input.Password, cancellationToken))
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["password"] = ["This is not the current password."] }
            );
        }
        if (await steps.CheckAsync(user.Id, input.Code, cancellationToken) == SecondStepCheck.Wrong)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["code"] = [WrongCode] });
        await steps.TurnOffAsync(user.Id, cancellationToken);
        Logger(context).LogSecurityWarning("Second step: {User} turned theirs off", user.UserName);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> TurnOffTheirsAsync(
        [AsParameters] SecondStepResetServices services,
        int id,
        CancellationToken cancellationToken,
        bool askNew = false
    )
    {
        var (context, _, accounts) = services;
        var current = context.RequestServices.GetRequiredService<CurrentAccess>();
        if (await AccountReach.CheckAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        // Its passkeys go too: they answer the second step as well (agents/docs/features/passkeys.md).
        var ways = context.RequestServices.GetRequiredService<SecondStepWays>();
        if (!await ways.ResetAsync(id, cancellationToken) && !askNew)
            return TypedResults.NotFound();
        if (askNew)
            await accounts.SetSecondStepAskedAsync(id, true, cancellationToken);
        Logger(context)
            .LogSecurityWarning(
                "Second step: account {Account}'s reset by {Actor}; a new one asked: {Asked}",
                id,
                (await current.GetAsync()).User?.UserName,
                askNew
            );
        if (await accounts.GetUserAsync(id, cancellationToken) is { } account)
            AccountNotices.SecondStepReset(context, account, askNew);
        return TypedResults.NoContent();
    }

    private const string WrongCode = "Wrong code: type the one your app shows now.";

    private static ProblemHttpResult TooMany() =>
        TypedResults.Problem(
            "Too many failed attempts: try again in a few minutes.",
            statusCode: StatusCodes.Status400BadRequest
        );

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SecondStepEndpoints));
}
