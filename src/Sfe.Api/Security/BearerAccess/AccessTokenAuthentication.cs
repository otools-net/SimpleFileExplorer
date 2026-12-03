using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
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
/// The personal access tokens' scheme (agents/docs/features/access-tokens.md): a request sending
/// <c>Authorization: Bearer sfe_…</c> is the token's account, with the same claims as its session cookie plus the
/// token's id (<see cref="TokenClaim"/>); its limits go to <see cref="CurrentAccess"/> as a request feature
/// (<see cref="BearerTokens.TokenOf"/>). The cookie's own check (<see cref="SfeSession.ValidateAsync"/>) doesn't run
/// here: the account is read again at each request, a disabled or deleted one refused, and a Local server takes
/// administrators only. Wrong tokens count against their address (<see cref="SignInThrottle"/>, as sign-ins), and
/// the log names them by their lookup part only, never by their secret.
/// </summary>
public sealed class AccessTokenAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggers,
    UrlEncoder encoder,
    AccessTokens tokens,
    AccessService accounts,
    SignInThrottle throttle,
    MigrationCoordinator migration,
    IConfiguration configuration
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggers, encoder)
{
    /// <summary>The authentication scheme of access tokens.</summary>
    public const string SchemeName = "AccessToken";

    /// <summary>The scheme every request starts with: the token's with a bearer, otherwise the cookie's.</summary>
    public const string SelectingScheme = "Sfe";

    /// <summary>The id of the token the request came with.</summary>
    public const string TokenClaim = "sfe:token";

    /// <summary>
    /// The name an address's wrong tokens are counted under as a whole in <see cref="SignInThrottle"/>: once per
    /// lookup part tried (<see cref="DifferentLookups"/> times the sign-ins' limit), so that a few wrong tokens don't
    /// refuse every token of a shared address. No account name holds a control character: never a sign-in's count.
    /// </summary>
    internal const string ThrottleName = "\u0001access-token";

    /// <summary>How many times the sign-ins' limit of different wrong lookup parts blocks the whole address.</summary>
    internal const int DifferentLookups = 4;

    /// <inheritdoc/>
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (BearerTokens.Presented(Request) is not { } presented)
            return AuthenticateResult.NoResult();
        // An install waiting for its update may lack the tokens' table: nothing but the update page answers anyway.
        if (migration.IsBlocking)
            return AuthenticateResult.Fail("SFE waits for its update.");
        if (!tokens.Options.Enabled)
            return AuthenticateResult.Fail("Access tokens are turned off.");

        var caller = AddressKeys.Of(Context);
        var lookup = AccessTokenSecret.TryParse(presented, out var part, out _) ? part : null;
        if (
            throttle.LockedUntil(ThrottleName, caller) is not null
            || throttle.LockedUntil(LookupThrottleName(lookup), caller) is not null
        )
        {
            return AuthenticateResult.Fail("Too many wrong tokens from this address.");
        }

        var token = await tokens.FindAsync(presented, Address, Context.RequestAborted);
        if (token is null)
            return Refused(lookup, caller);
        return await AcceptAsync(token);
    }

    /// <summary>A 401 that says it wants a token, for programs (no cookie is touched, nothing redirects).</summary>
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
        return Task.CompletedTask;
    }

    private string? Address => Context.Connection.RemoteIpAddress?.ToString();

    /// <summary>The token's account, when it may still use the server.</summary>
    private async Task<AuthenticateResult> AcceptAsync(PresentedAccessToken token)
    {
        var user = await accounts.GetSessionUserAsync(token.UserId, Context.RequestAborted);
        if (user is null || user.Disabled)
        {
            Logger.LogSecurityWarning(
                "Access token {TokenId} “{TokenName}” refused from {Address}: its account is disabled or deleted",
                token.Id,
                token.Name,
                Address
            );
            return AuthenticateResult.Fail("The token's account is disabled.");
        }

        // A Local server lets only administrators in (ServerModes), whatever they sign in with.
        var isLocal = ServerModes.IsLocal(configuration);
        if (isLocal && !await accounts.IsAdministratorAsync(user.Id, Context.RequestAborted))
        {
            Logger.LogSecurityWarning(
                "Access token {TokenId} “{TokenName}” of {User} refused from {Address}: SFE is in Local mode, only "
                    + "administrators use it",
                token.Id,
                token.Name,
                user.UserName,
                Address
            );
            return AuthenticateResult.Fail("SFE is in Local mode.");
        }

        Context.Features.Set(token);
        return AuthenticateResult.Success(new AuthenticationTicket(Principal(user, token), SchemeName));
    }

    /// <summary>The name one lookup part's wrong tokens are counted under, beside the address.</summary>
    internal static string LookupThrottleName(string? lookup) => ThrottleName + ":" + (lookup ?? "");

    /// <summary>
    /// Counts a wrong token against its lookup part from this address and, the first time that part fails, against
    /// the address as a whole.
    /// </summary>
    private AuthenticateResult Refused(string? lookup, string caller)
    {
        var name = LookupThrottleName(lookup);
        var newPart = !throttle.IsCounting(name, caller);
        var partLocked = throttle.Failed(name, caller);
        var addressLocked = newPart ? throttle.Failed(ThrottleName, caller, DifferentLookups) : null;
        // The lookup part names the row (lists show it at the start of the prefix); the secret never goes anywhere.
        var named = lookup is null ? "not an SFE token" : AccessTokenSecret.Scheme + lookup;
        if (addressLocked is { } blocked)
        {
            Logger.LogSecurityWarning(
                "Access token {Token} refused from {Address}: unknown, wrong, revoked or expired; that address tried "
                    + "too many different tokens and is now refused every token until {Until:u}",
                named,
                Address,
                blocked
            );
        }
        else if (partLocked is { } until)
        {
            Logger.LogSecurityWarning(
                "Access token {Token} refused from {Address}: unknown, wrong, revoked or expired; that address is now "
                    + "refused that token until {Until:u}",
                named,
                Address,
                until
            );
        }
        else
        {
            Logger.LogSecurityWarning(
                "Access token {Token} refused from {Address}: unknown, wrong, revoked or expired",
                named,
                Address
            );
        }
        return AuthenticateResult.Fail("Unknown, wrong, revoked or expired token.");
    }

    private static ClaimsPrincipal Principal(SessionUser user, PresentedAccessToken token)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.UserName),
            new(SfeSession.StampClaim, user.SecurityStamp),
            new(TokenClaim, token.Id.ToString(CultureInfo.InvariantCulture)),
        ];
        if (token.TenantId is { } tenant)
            claims.Add(new Claim(SfeSession.TenantClaim, tenant.ToString(CultureInfo.InvariantCulture)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
    }
}
