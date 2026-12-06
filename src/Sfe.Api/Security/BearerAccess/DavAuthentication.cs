using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Otools.Net.Sfe.Api.Security.BearerAccess;

/// <summary>
/// The network drive's scheme (agents/docs/features/webdav-server.md, §2), the only one on <c>/dav</c> whatever the
/// request carries: a browser's session cookie is never read there. <c>Authorization: Basic</c> with the account's
/// sign-in name and an access token as the password, or <c>Authorization: Bearer</c> with the token alone; never the
/// account's password. The token goes through the same <see cref="TokenCheck"/> as the API's bearers, so a wrong
/// password counts exactly as a wrong bearer, and a name that isn't the token's account counts as a wrong token.
/// </summary>
public sealed class DavAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggers,
    UrlEncoder encoder,
    TokenCheck check
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggers, encoder)
{
    /// <summary>The authentication scheme of the network drive.</summary>
    public const string SchemeName = "WebDav";

    /// <summary>The challenge a WebDAV client answers with a name and a password.</summary>
    public const string BasicChallenge = "Basic realm=\"SFE\", charset=\"UTF-8\"";

    private const string BasicPrefix = "Basic ";

    /// <inheritdoc/>
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (BearerTokens.Presented(Request) is { } bearer)
            return check.CheckAsync(Context, new TokenAttempt(bearer, null, SchemeName), Logger);
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(BasicPrefix, StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(AuthenticateResult.NoResult());
        // Not a name and a password: counted as a token that isn't one.
        var attempt = BasicAttempt(header[BasicPrefix.Length..].Trim()) ?? new TokenAttempt(header, null, SchemeName);
        return check.CheckAsync(Context, attempt, Logger);
    }

    /// <summary>
    /// 401 asking for a name and a password (and for a bearer when one was sent), with a sentence and nothing else:
    /// no cookie, no redirection.
    /// </summary>
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = BearerTokens.IsBearer(Request)
            ? new StringValues([BasicChallenge, "Bearer error=\"invalid_token\""])
            : new StringValues(BasicChallenge);
        Response.ContentType = "text/plain; charset=utf-8";
        await Response.WriteAsync(
            "Sign in with your account's name and one of your access tokens as the password.",
            Context.RequestAborted
        );
    }

    /// <summary>The name and the token of a Basic header's value; null when it holds no name and password.</summary>
    internal static TokenAttempt? BasicAttempt(string encoded)
    {
        string decoded;
        try
        {
            decoded = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(encoded));
        }
        catch (Exception ex) when (ex is FormatException or DecoderFallbackException)
        {
            return null;
        }
        var colon = decoded.IndexOf(':', StringComparison.Ordinal);
        return colon <= 0 ? null : new TokenAttempt(decoded[(colon + 1)..], decoded[..colon], SchemeName);
    }
}
