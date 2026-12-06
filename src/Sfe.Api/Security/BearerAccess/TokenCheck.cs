using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Security.BearerAccess;

/// <summary>
/// The check of an access token presented by a request, shared by the bearers of the API
/// (<see cref="AccessTokenAuthentication"/>) and the network drive's passwords (<see cref="DavAuthentication"/>), so
/// that a wrong token counts the same whichever way it came: parsed, throttled per address and per lookup part
/// (<see cref="SignInThrottle"/>), found (<see cref="AccessTokens.FindAsync"/>), its account read again (disabled or
/// deleted refused; a Local server takes administrators only), and a wrong one logged by its lookup part only.
/// </summary>
public sealed class TokenCheck(
    AccessTokens tokens,
    AccessService accounts,
    SignInThrottle throttle,
    MigrationCoordinator migration,
    IConfiguration configuration
)
{
    /// <summary>
    /// The account <paramref name="attempt"/> signs in as, with the token's claims, when the token is right (and,
    /// when the attempt names an account, of that account); a failure otherwise, counted against the address.
    /// </summary>
    public async Task<AuthenticateResult> CheckAsync(HttpContext context, TokenAttempt attempt, ILogger logger)
    {
        // An install waiting for its update may lack the tokens' table: nothing but the update page answers anyway.
        if (migration.IsBlocking)
            return AuthenticateResult.Fail("SFE waits for its update.");
        if (!tokens.Options.Enabled)
            return AuthenticateResult.Fail("Access tokens are turned off.");

        var caller = AddressKeys.Of(context);
        var lookup = AccessTokenSecret.TryParse(attempt.Presented, out var part, out _) ? part : null;
        if (
            throttle.LockedUntil(AccessTokenAuthentication.ThrottleName, caller) is not null
            || throttle.LockedUntil(AccessTokenAuthentication.LookupThrottleName(lookup), caller) is not null
        )
        {
            return AuthenticateResult.Fail("Too many wrong tokens from this address.");
        }

        var address = context.Connection.RemoteIpAddress?.ToString();
        var token = await tokens.FindAsync(attempt.Presented, address, context.RequestAborted);
        if (token is null)
            return Refused(context, lookup, logger);
        return await AcceptAsync(context, token, attempt, lookup, logger);
    }

    /// <summary>The token's account, when it may still use the server (and is the account named).</summary>
    private async Task<AuthenticateResult> AcceptAsync(
        HttpContext context,
        PresentedAccessToken token,
        TokenAttempt attempt,
        string? lookup,
        ILogger logger
    )
    {
        var address = context.Connection.RemoteIpAddress?.ToString();
        var user = await accounts.GetSessionUserAsync(token.UserId, context.RequestAborted);
        if (user is null || user.Disabled)
        {
            logger.LogSecurityWarning(
                "Access token {TokenId} “{TokenName}” refused from {Address}: its account is disabled or deleted",
                token.Id,
                token.Name,
                address
            );
            return AuthenticateResult.Fail("The token's account is disabled.");
        }

        // A name with the token (Basic) must be the token's account: another name counts as a wrong token.
        if (attempt.UserName is { } named && !string.Equals(named, user.UserName, StringComparison.OrdinalIgnoreCase))
            return Refused(context, lookup, logger);

        // A Local server lets only administrators in (ServerModes), whatever they sign in with.
        var isLocal = ServerModes.IsLocal(configuration);
        if (isLocal && !await accounts.IsAdministratorAsync(user.Id, context.RequestAborted))
        {
            logger.LogSecurityWarning(
                "Access token {TokenId} “{TokenName}” of {User} refused from {Address}: SFE is in Local mode, only "
                    + "administrators use it",
                token.Id,
                token.Name,
                user.UserName,
                address
            );
            return AuthenticateResult.Fail("SFE is in Local mode.");
        }

        context.Features.Set(token);
        var principal = Principal(user, token, attempt.Scheme);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, attempt.Scheme));
    }

    /// <summary>
    /// Counts a wrong token against its lookup part from this address and, the first time that part fails, against
    /// the address as a whole.
    /// </summary>
    private AuthenticateResult Refused(HttpContext context, string? lookup, ILogger logger)
    {
        var caller = AddressKeys.Of(context);
        var address = context.Connection.RemoteIpAddress?.ToString();
        var name = AccessTokenAuthentication.LookupThrottleName(lookup);
        var newPart = !throttle.IsCounting(name, caller);
        var partLocked = throttle.Failed(name, caller);
        var addressLocked = newPart
            ? throttle.Failed(
                AccessTokenAuthentication.ThrottleName,
                caller,
                AccessTokenAuthentication.DifferentLookups
            )
            : null;
        // The lookup part names the row (lists show it at the start of the prefix); the secret never goes anywhere.
        var named = lookup is null ? "not an SFE token" : AccessTokenSecret.Scheme + lookup;
        if (addressLocked is { } blocked)
        {
            logger.LogSecurityWarning(
                "Access token {Token} refused from {Address}: unknown, wrong, revoked or expired; that address tried "
                    + "too many different tokens and is now refused every token until {Until:u}",
                named,
                address,
                blocked
            );
        }
        else if (partLocked is { } until)
        {
            logger.LogSecurityWarning(
                "Access token {Token} refused from {Address}: unknown, wrong, revoked or expired; that address is now "
                    + "refused that token until {Until:u}",
                named,
                address,
                until
            );
        }
        else
        {
            logger.LogSecurityWarning(
                "Access token {Token} refused from {Address}: unknown, wrong, revoked or expired",
                named,
                address
            );
        }
        return AuthenticateResult.Fail("Unknown, wrong, revoked or expired token.");
    }

    private static ClaimsPrincipal Principal(SessionUser user, PresentedAccessToken token, string scheme)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.UserName),
            new(SfeSession.StampClaim, user.SecurityStamp),
            new(AccessTokenAuthentication.TokenClaim, token.Id.ToString(CultureInfo.InvariantCulture)),
        ];
        if (token.TenantId is { } tenant)
            claims.Add(new Claim(SfeSession.TenantClaim, tenant.ToString(CultureInfo.InvariantCulture)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, scheme));
    }
}
