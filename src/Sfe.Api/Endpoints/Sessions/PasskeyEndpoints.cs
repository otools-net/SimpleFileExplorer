using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// Signing in with a passkey (agents/docs/features/passkeys.md): without a name or password (the authenticator must
/// verify its user), or as the second step after a right password (<see cref="SecondStepEndpoints"/>). Each sign-in
/// takes two requests: the options with a new challenge, then the authenticator's answer. Both are anonymous, under
/// the sign-in rate limit; refused answers are counted as wrong passwords.
/// </summary>
public static class PasskeyEndpoints
{
    /// <summary>The name refused passkey sign-ins without a password are counted under, per address.</summary>
    private const string ThrottleName = "\u0001passkey";

    /// <summary>Maps <c>/session/passkey…</c> and <c>/session/second-step/passkey…</c>.</summary>
    public static RouteGroupBuilder MapPasskeyEndpoints(this RouteGroupBuilder api)
    {
        var session = api.MapGroup("/session")
            .WithTags("Session")
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .SessionOnly();
        session
            .MapPost("/passkey/options", SignInOptions)
            .WithName("StartPasskeySignIn")
            .WithSummary("Starts a sign-in with a passkey: the options for navigator.credentials.get().")
            .WithDescription(
                "The challenge works once, for 5 minutes, in this browser only (cookie `sfe.passkey`). 400 when "
                    + "passkeys can't be used at this address (the detail says why)."
            );
        session
            .MapPost("/passkey", SignInAsync)
            .WithName("SignInWithPasskey")
            .WithSummary("Signs in with the passkey that answered the challenge; no name or password is needed.")
            .WithDescription(
                "The authenticator must have verified its user (PIN, fingerprint, face). Refused answers are counted "
                    + "per address as wrong passwords."
            );
        session
            .MapPost("/second-step/passkey/options", SecondStepOptionsAsync)
            .WithName("StartPasskeySecondStep")
            .WithSummary("Starts the second step with a passkey, after a right password: the options for get().");
        session
            .MapPost("/second-step/passkey", SecondStepAsync)
            .WithName("CompleteSecondStepWithPasskey")
            .WithSummary("Finishes a sign-in whose password was right with one of the account's passkeys.");
        return api;
    }

    private static Results<Ok<PasskeyRequestOptions>, ProblemHttpResult> SignInOptions(
        HttpContext context,
        PendingPasskeys pending
    )
    {
        var (party, problem) = PasskeySites.Of(context);
        if (party is null)
            return Problem(problem!);
        var browser = PasskeyBrowsers.Ensure(context);
        return pending.Issue(PasskeyCeremony.SignIn, party, null, browser) is { } issued
            ? TypedResults.Ok(PasskeyOptions.Request(issued, []))
            : Busy();
    }

    private static async Task<Results<Ok<SessionInfo>, ProblemHttpResult>> SignInAsync(
        [AsParameters] PasskeySignInServices services,
        PasskeySignIn input
    )
    {
        var (context, pending, store, throttle, accounts) = services;
        var caller = AddressKeys.Of(context);
        if (throttle.LockedUntil(ThrottleName, caller) is not null)
            return TooMany();
        var answer = PasskeyAnswer.Of(input.Credential);
        var taken = pending.Take(answer?.Client.Challenge, PasskeyCeremony.SignIn, PasskeyBrowsers.Read(context));
        if (answer is null || taken is null)
            return Expired();

        var passkey = await new PasskeyAssertions(context, store).CheckAsync(taken, answer, userId: null);
        if (passkey is null)
            return throttle.Failed(ThrottleName, caller) is null ? NotThisPasskey() : TooMany();
        throttle.Succeeded(ThrottleName, caller);

        var user = await accounts.GetSessionUserAsync(passkey.UserId, context.RequestAborted);
        if (await RefusedAccountAsync(services, user) is { } refused)
            return refused;
        Logger(context)
            .LogSecurityWarning(
                "Signed in with passkey {Passkey}: {User} from {Address}",
                passkey.Name,
                user!.UserName,
                context.Connection.RemoteIpAddress?.ToString()
            );
        return TypedResults.Ok(await SignInCompletion.CompleteAsync(context, user, input.Remember, null, false));
    }

    /// <summary>
    /// Why the passkey's account may not sign in: disabled, not local, or not an administrator in Local mode.
    /// </summary>
    private static async Task<ProblemHttpResult?> RefusedAccountAsync(PasskeySignInServices services, SessionUser? user)
    {
        var context = services.Context;
        string? why = user switch
        {
            null => "the account is gone",
            { Disabled: true } => "the account is disabled",
            { IsLocal: false } => "the account comes from a directory or a provider",
            _ when ServerModes.IsLocal(context.RequestServices.GetRequiredService<IConfiguration>())
                    && !await services.Accounts.IsAdministratorAsync(user.Id, context.RequestAborted) =>
                "SFE is in Local mode, only administrators sign in",
            _ => null,
        };
        if (why is null)
            return null;
        Logger(context)
            .LogSecurityWarning(
                "Passkey sign-in refused for {User} from {Address}: {Reason}",
                user?.UserName,
                context.Connection.RemoteIpAddress?.ToString(),
                why
            );
        return user is { Disabled: true }
            ? Problem("This account is disabled.")
            : Problem("This passkey can't sign in to SFE. Sign in with your name and password.");
    }

    private static async Task<Results<Ok<PasskeyRequestOptions>, ProblemHttpResult>> SecondStepOptionsAsync(
        [AsParameters] PasskeySignInServices services,
        SecondStepTickets tickets,
        PasskeySecondStepStart input
    )
    {
        var (context, pending, store, _, _) = services;
        var (party, problem) = PasskeySites.Of(context);
        if (party is null)
            return Problem(problem!);
        if (await SecondStepEndpoints.ReadTicketAsync(context, tickets, input.Ticket) is not var (_, user))
            return SecondStepEndpoints.ExpiredTicket();
        var browser = PasskeyBrowsers.Ensure(context);
        var credentials = await store.CredentialsOfAsync(user.Id, context.RequestAborted);
        if (credentials.Count == 0)
            return Problem("This account has no passkey. Type the code that your app shows.");
        return pending.Issue(PasskeyCeremony.SecondStep, party, user.Id, browser) is { } issued
            ? TypedResults.Ok(PasskeyOptions.Request(issued, credentials))
            : Busy();
    }

    private static async Task<Results<Ok<SessionInfo>, ProblemHttpResult>> SecondStepAsync(
        [AsParameters] PasskeySignInServices services,
        SecondStepTickets tickets,
        PasskeySecondStep input
    )
    {
        var (context, pending, store, throttle, _) = services;
        if (await SecondStepEndpoints.ReadTicketAsync(context, tickets, input.Ticket) is not var (ticket, user))
            return SecondStepEndpoints.ExpiredTicket();
        var name = SecondStepEndpoints.ThrottleNameOf(user);
        var caller = SecondStepEndpoints.CallerOf(context, ticket);
        if (throttle.LockedUntil(name, caller) is not null)
            return TooMany();

        var answer = PasskeyAnswer.Of(input.Credential);
        var taken = pending.Take(answer?.Client.Challenge, PasskeyCeremony.SecondStep, PasskeyBrowsers.Read(context));
        if (answer is null || taken is null || taken.UserId != user.Id)
            return Expired();
        if (await new PasskeyAssertions(context, store).CheckAsync(taken, answer, user.Id) is null)
            return throttle.Failed(name, caller) is null ? NotThisPasskey() : TooMany();

        throttle.Succeeded(name, caller);
        return TypedResults.Ok(
            await SignInCompletion.CompleteAsync(context, user, ticket.Remember, ticket.Device, ticket.PasswordWeak)
        );
    }

    private static ProblemHttpResult Problem(string detail) =>
        TypedResults.Problem(detail, statusCode: StatusCodes.Status400BadRequest);

    private static ProblemHttpResult Expired() =>
        Problem("This passkey request has expired, or it was made in another browser. Try again.");

    private static ProblemHttpResult NotThisPasskey() =>
        Problem("SFE could not sign you in with this passkey. It may have been removed from its account.");

    private static ProblemHttpResult TooMany() => Problem("Too many failed attempts: try again in a few minutes.");

    private static ProblemHttpResult Busy() =>
        TypedResults.Problem(
            "Too many passkey requests are waiting. Try again in a few minutes.",
            statusCode: StatusCodes.Status503ServiceUnavailable
        );

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PasskeyEndpoints));
}
