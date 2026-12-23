using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Passkeys;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// One's own passkeys on My account (agents/docs/features/passkeys.md): listed, added, renamed, removed. Right
/// <c>account.password</c> (a passkey is a way to sign in, as the password), session only, local accounts only (a
/// directory's or a provider's account signs in there). Adding and removing need the password typed again: a session
/// taken over can't leave a passkey of its own behind, nor remove the owner's.
/// </summary>
public static class OwnPasskeyEndpoints
{
    /// <summary>The name an account's wrong passwords on these routes are counted under (with the account's).</summary>
    private const string ThrottleSuffix = "\u0001passkey";

    /// <summary>Maps <c>/me/passkeys…</c>.</summary>
    public static RouteGroupBuilder MapOwnPasskeyEndpoints(this RouteGroupBuilder api)
    {
        var mine = api.MapGroup("/me/passkeys").WithTags("Session").RequireRight(Rights.OwnPassword).SessionOnly();
        mine.MapGet("/", ListAsync)
            .WithName("GetOwnPasskeys")
            .WithSummary("The account's passkeys, and whether passkeys work at this address.");
        mine.MapPost("/options", StartAsync)
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("StartAddingOwnPasskey")
            .WithSummary("Starts adding a passkey, with the password: the options for navigator.credentials.create().")
            .WithDescription("The challenge works once, for 5 minutes, in this session only.");
        mine.MapPost("/", AddAsync)
            .WithName("AddOwnPasskey")
            .WithSummary("Keeps the passkey that the authenticator made, with its name.")
            .WithDescription(
                "Once the account has a passkey, a sign-in with its password asks for it (or the app's code)."
            );
        mine.MapPut("/{id:int}", RenameAsync).WithName("RenameOwnPasskey").WithSummary("Renames one of the passkeys.");
        mine.MapDelete("/{id:int}", RemoveAsync)
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("RemoveOwnPasskey")
            .WithSummary("Removes one of the passkeys, with the password.");
        return api;
    }

    private static async Task<Results<Ok<OwnPasskeys>, ProblemHttpResult>> ListAsync(
        HttpContext context,
        PasskeyStore store,
        CurrentAccess current
    )
    {
        if (await LocalUserAsync(current) is not { } user)
            return NotLocal();
        var (party, problem) = PasskeySites.Of(context);
        var code = await context
            .RequestServices.GetRequiredService<Core.Access.TwoStep.SecondSteps>()
            .IsOnAsync(user.Id, context.RequestAborted);
        var passkeys = await store.ListAsync(user.Id, context.RequestAborted);
        return TypedResults.Ok(new OwnPasskeys(passkeys, problem, party?.Origin, code));
    }

    private static async Task<Results<Ok<PasskeyCreationOptions>, ValidationProblem, ProblemHttpResult>> StartAsync(
        HttpContext context,
        PasskeyStore store,
        CurrentAccess current,
        PasskeyPassword input
    )
    {
        if (await LocalUserAsync(current) is not { } user)
            return NotLocal();
        var (party, problem) = PasskeySites.Of(context);
        if (party is null)
            return TypedResults.Problem(problem, statusCode: StatusCodes.Status400BadRequest);
        if (await WrongPasswordAsync(context, user, input.Password) is { } wrong)
            return wrong;
        var cancellationToken = context.RequestAborted;
        var handle = await store.UserHandleOfAsync(user.Id, cancellationToken);
        var issued = context
            .RequestServices.GetRequiredService<PendingPasskeys>()
            .Issue(PasskeyCeremony.Register, party, user.Id, context.User.SessionId()!, handle);
        if (issued is null)
            return TypedResults.Problem(Busy, statusCode: StatusCodes.Status503ServiceUnavailable);
        var existing = await store.CredentialsOfAsync(user.Id, cancellationToken);
        return TypedResults.Ok(PasskeyOptions.Creation(issued, user, handle, existing));
    }

    private static async Task<Results<Ok<PasskeyInfo>, ProblemHttpResult>> AddAsync(
        HttpContext context,
        PasskeyStore store,
        CurrentAccess current,
        PasskeyAddition input
    )
    {
        if (await LocalUserAsync(current) is not { } user)
            return NotLocal();
        var answer = PasskeyAnswer.Of(input.Credential);
        var taken = context
            .RequestServices.GetRequiredService<PendingPasskeys>()
            .Take(answer?.Client.Challenge, PasskeyCeremony.Register, context.User.SessionId());
        if (answer is null || taken is null || taken.UserId != user.Id)
            return Problem("This request to add a passkey has expired. Try again.");

        NewPasskey made;
        try
        {
            var attestation = PasskeyAnswer.Bytes(answer.Response.AttestationObject) ?? [];
            made = WebAuthnChecks.CheckRegistration(taken.Party, answer.Client, taken.Challenge, attestation);
        }
        catch (PasskeyRefusedException e)
        {
            Logger(context).LogSecurityWarning("Passkey of {User} refused: {Reason}", user.UserName, e.Message);
            return Problem("SFE could not add this passkey, because the browser's answer was not valid. Try again.");
        }

        var row = new NewPasskeyRow(made, input.Name, taken.UserHandle!, Transports(answer.Response.Transports));
        if (await store.AddAsync(user.Id, row, context.RequestAborted) is not { } added)
        {
            return Problem(
                "SFE could not add this passkey. It is already saved, or your account has "
                    + $"{PasskeyStore.MaxPerAccount} passkeys, which is the most it can have."
            );
        }
        Logger(context).LogSecurityWarning("Passkey {Passkey} added by {User}", added.Name, user.UserName);
        return TypedResults.Ok(added);
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> RenameAsync(
        int id,
        PasskeyStore store,
        CurrentAccess current,
        PasskeyName input,
        CancellationToken cancellationToken
    )
    {
        if (await LocalUserAsync(current) is not { } user)
            return NotLocal();
        return await store.RenameAsync(user.Id, id, input.Name, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> RemoveAsync(
        HttpContext context,
        int id,
        PasskeyStore store,
        CurrentAccess current,
        [Microsoft.AspNetCore.Mvc.FromBody] PasskeyPassword input
    )
    {
        if (await LocalUserAsync(current) is not { } user)
            return NotLocal();
        if (await WrongPasswordAsync(context, user, input.Password) is { } wrong)
            return wrong;
        if (!await store.RemoveAsync(user.Id, id, context.RequestAborted))
            return TypedResults.NotFound();
        Logger(context).LogSecurityWarning("Passkey {Passkey} removed by {User}", id, user.UserName);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// The password typed again: wrong ones answer a validation problem, counted as wrong passwords for the account
    /// from this address; null when it is right.
    /// </summary>
    private static async Task<ValidationProblem?> WrongPasswordAsync(
        HttpContext context,
        SessionUser user,
        string? typed
    )
    {
        var throttle = context.RequestServices.GetRequiredService<SignInThrottle>();
        var name = user.UserName + ThrottleSuffix;
        var caller = AddressKeys.Of(context);
        var accounts = context.RequestServices.GetRequiredService<AccessService>();
        string? error = null;
        if (throttle.LockedUntil(name, caller) is not null)
        {
            error = "Too many wrong passwords: try again in a few minutes.";
        }
        else if (!await accounts.IsPasswordAsync(user.Id, typed, context.RequestAborted))
        {
            throttle.Failed(name, caller);
            Logger(context)
                .LogSecurityWarning(
                    "Passkeys: wrong password of {User} from {Address}",
                    user.UserName,
                    context.Connection.RemoteIpAddress?.ToString()
                );
            error = "This is not the current password.";
        }
        if (error is null)
        {
            throttle.Succeeded(name, caller);
            return null;
        }
        return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["password"] = [error] });
    }

    private static async Task<SessionUser?> LocalUserAsync(CurrentAccess current) =>
        (await current.GetAsync()).User is { IsLocal: true } user ? user : null;

    /// <summary>The transports the browser named, as kept (known words only).</summary>
    private static string? Transports(IReadOnlyList<string>? transports)
    {
        string[] known = ["ble", "hybrid", "internal", "nfc", "smart-card", "usb"];
        var kept = transports?.Where(known.Contains).Distinct().ToList();
        return kept is { Count: > 0 } ? string.Join(',', kept) : null;
    }

    private const string Busy = "Too many passkey requests are waiting. Try again in a few minutes.";

    private static ProblemHttpResult Problem(string detail) =>
        TypedResults.Problem(detail, statusCode: StatusCodes.Status400BadRequest);

    private static ProblemHttpResult NotLocal() =>
        TypedResults.Problem(
            "Passkeys are only for accounts that have a password in SFE. Your account signs in through a directory "
                + "or another sign-in service.",
            statusCode: StatusCodes.Status403Forbidden
        );

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(OwnPasskeyEndpoints));
}
