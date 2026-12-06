using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.SigningIn;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>Signing in by name and password (see <see cref="SessionEndpoints"/>).</summary>
public static partial class SessionEndpoints
{
    private static async Task<Results<Ok<SessionInfo>, ProblemHttpResult>> SignInAsync(
        [AsParameters] SessionServices services,
        SignInService signIn,
        IConfiguration configuration,
        SignInRequest request,
        CancellationToken cancellationToken
    )
    {
        var (context, accounts, _, throttle, loggers) = services;
        // Counted per name and address (SignInThrottle): a stranger's failures don't lock the account's owner out.
        // An IPv6 visitor counts as its /64 (AddressKeys); the log keeps the address whole. A browser that signed in
        // to this account before counts as itself, wherever it is (KnownDevices).
        var address = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        var devices = context.RequestServices.GetRequiredService<KnownDevices>();
        var device = await devices.DeviceOfAsync(context.Request, request.UserName, accounts, cancellationToken);
        var caller = device is null ? AddressKeys.Of(context) : KnownDevices.ThrottleKey(device);
        var logger = loggers.CreateLogger(typeof(SessionEndpoints));
        var attempt = new SignInAttempt(logger, throttle, request.UserName, caller, address);
        if (attempt.Blocked() is { } blocked)
            return blocked;

        var result = await signIn.SignInAsync(
            request.UserName,
            request.Password,
            device is not null,
            cancellationToken
        );
        if (attempt.Refused(result) is { } refused)
            return refused;

        throttle.Succeeded(request.UserName, caller);
        if (
            ServerModes.IsLocal(configuration)
            && !await accounts.IsAdministratorAsync(result.User!.Id, cancellationToken)
        )
        {
            return attempt.LocalAdministratorsOnly();
        }

        var signedIn = new SignedIn(result.User!, request, device);
        return TypedResults.Ok(await CompleteSignInAsync(context, accounts, signedIn, cancellationToken));
    }

    /// <summary>The account whose password was right, as the request asked, from <paramref name="Device"/>.</summary>
    private sealed record SignedIn(SessionUser User, SignInRequest Request, string? Device);

    /// <summary>
    /// The session opened for <paramref name="signedIn"/>, or a ticket for its second step: nobody is signed in until
    /// its code comes (SecondStepEndpoints).
    /// </summary>
    private static async Task<SessionInfo> CompleteSignInAsync(
        HttpContext context,
        AccessService accounts,
        SignedIn signedIn,
        CancellationToken cancellationToken
    )
    {
        var (user, request, device) = signedIn;
        // The only moment the password is known: a weak one is told, never refused (audit B3).
        var administrator = await accounts.IsAdministratorAsync(user.Id, cancellationToken);
        var weak =
            PasswordRules.Error(request.Password, user.UserName, accounts.MinimumPasswordLength(administrator))
            is not null;
        var ways = await context
            .RequestServices.GetRequiredService<SecondStepWays>()
            .OfAsync(user.Id, cancellationToken);
        if (ways.Any)
        {
            var ticket = context
                .RequestServices.GetRequiredService<SecondStepTickets>()
                .Issue(user, request.Remember, device, weak);
            return await DescribeAsync(context) with
            {
                SecondStep = ticket,
                SecondStepCode = ways.Code,
                SecondStepPasskey = ways.Passkey,
            };
        }
        return await SignInCompletion.CompleteAsync(context, user, request.Remember, device, weak);
    }

    /// <summary>
    /// One try at signing in, from one caller (an address or a known browser): its refusals, each logged with the
    /// name and the address.
    /// </summary>
    private sealed class SignInAttempt(
        ILogger logger,
        SignInThrottle throttle,
        string? userName,
        string caller,
        string address
    )
    {
        private readonly string? _name = userName?.Trim();

        /// <summary>Refused before the password is checked: this caller failed too often for this account.</summary>
        public ProblemHttpResult? Blocked()
        {
            if (throttle.LockedUntil(userName, caller) is not { } waiting)
                return null;
            logger.LogSecurityWarning(
                "Sign-in refused for {User} from {Address}: that address is blocked for that account after wrong "
                    + "passwords",
                _name,
                address
            );
            return LockedOut(waiting.UtcDateTime);
        }

        /// <summary>Why <paramref name="result"/> signs nobody in; null when its password was right.</summary>
        public ProblemHttpResult? Refused(SignInResult result)
        {
            switch (result.Status)
            {
                case SignInStatus.LockedOut:
                    logger.LogSecurityWarning(
                        "Sign-in refused for {User} from {Address}: the account is locked",
                        _name,
                        address
                    );
                    return LockedOut(result.LockedUntil);
                case SignInStatus.Disabled:
                    logger.LogSecurityWarning(
                        "Sign-in refused for {User} from {Address}: the account is disabled",
                        _name,
                        address
                    );
                    return TypedResults.Problem(
                        "This account is disabled.",
                        statusCode: StatusCodes.Status400BadRequest
                    );
                case not SignInStatus.Ok:
                    return WrongPassword();
                default:
                    return null;
            }
        }

        /// <summary>A Local server lets only administrators in.</summary>
        public ProblemHttpResult LocalAdministratorsOnly()
        {
            logger.LogSecurityWarning(
                "Sign-in refused for {User} from {Address}: SFE is in Local mode, only administrators sign in",
                _name,
                address
            );
            return TypedResults.Problem(
                SessionEndpoints.LocalAdministratorsOnly,
                statusCode: StatusCodes.Status400BadRequest,
                type: LocalAdministratorsOnlyType
            );
        }

        /// <summary>A wrong name or password, counted: past the limit, this caller waits.</summary>
        private ProblemHttpResult WrongPassword()
        {
            if (throttle.Failed(userName, caller) is { } until)
            {
                logger.LogSecurityWarning(
                    "Sign-in refused for {User} from {Address}: wrong name or password; "
                        + "that address is now blocked for that account until {Until:u}",
                    _name,
                    address,
                    until
                );
                return LockedOut(until.UtcDateTime);
            }

            logger.LogSecurityWarning(
                "Sign-in refused for {User} from {Address}: wrong name or password",
                _name,
                address
            );
            return TypedResults.Problem("Wrong name or password.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private static ProblemHttpResult LockedOut(DateTime? until)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(((until ?? DateTime.UtcNow) - DateTime.UtcNow).TotalMinutes));
        return TypedResults.Problem(
            $"Too many failed attempts: try again in {minutes} minute{(minutes == 1 ? "" : "s")}.",
            statusCode: StatusCodes.Status400BadRequest
        );
    }
}
