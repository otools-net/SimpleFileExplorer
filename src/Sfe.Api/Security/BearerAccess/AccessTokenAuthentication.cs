using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;

namespace Otools.Net.Sfe.Api.Security.BearerAccess;

/// <summary>
/// The personal access tokens' scheme (agents/docs/features/access-tokens.md): a request sending
/// <c>Authorization: Bearer sfe_…</c> is the token's account, with the same claims as its session cookie plus the
/// token's id (<see cref="TokenClaim"/>); its limits go to <see cref="CurrentAccess"/> as a request feature
/// (<see cref="BearerTokens.TokenOf"/>). The cookie's own check (<see cref="SfeSession.ValidateAsync"/>) doesn't run
/// here: <see cref="TokenCheck"/> reads the account again at each request, refuses a disabled or deleted one, and a
/// Local server takes administrators only. Wrong tokens count against their address (<see cref="SignInThrottle"/>,
/// as sign-ins), and the log names them by their lookup part only, never by their secret.
/// </summary>
public sealed class AccessTokenAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggers,
    UrlEncoder encoder,
    TokenCheck check
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggers, encoder)
{
    /// <summary>The authentication scheme of access tokens.</summary>
    public const string SchemeName = "AccessToken";

    /// <summary>
    /// The scheme every request starts with: the network drive's on <c>/dav</c>, else the token's with a bearer,
    /// otherwise the cookie's.
    /// </summary>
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
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        BearerTokens.Presented(Request) is { } presented
            ? check.CheckAsync(Context, new TokenAttempt(presented, null, SchemeName), Logger)
            : Task.FromResult(AuthenticateResult.NoResult());

    /// <summary>A 401 that says it wants a token, for programs (no cookie is touched, nothing redirects).</summary>
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
        return Task.CompletedTask;
    }

    /// <summary>The name one lookup part's wrong tokens are counted under, beside the address.</summary>
    internal static string LookupThrottleName(string? lookup) => ThrottleName + ":" + (lookup ?? "");
}
