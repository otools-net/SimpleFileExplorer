using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// The authorization code flow with PKCE (OpenID Connect Core §3.1, RFC 7636): the provider's sign-in page with a
/// random state, nonce and S256 challenge; then the code exchanged, the ID token checked and the person read. Where the
/// state and verifier wait between the two is the caller's (the Api keeps them on the server, bound to the browser).
/// </summary>
public sealed class OidcSignIns(OidcClient client, ClientSecret secret)
{
    /// <summary>A new sign-in: the provider's page to send the browser to, and what to keep for its return.</summary>
    /// <param name="options">The settings.</param>
    /// <param name="redirectUri">Where the provider sends the browser back (registered there).</param>
    /// <param name="cancellationToken">Stops the discovery.</param>
    /// <exception cref="SingleSignOnException">The provider can't be used.</exception>
    public async Task<OidcStart> BeginAsync(
        SingleSignOnOptions options,
        string redirectUri,
        CancellationToken cancellationToken
    )
    {
        var provider = await client.DiscoverAsync(options, fresh: false, cancellationToken);
        var start = new OidcStart(provider.AuthorizationEndpoint, Random(), Random(), Random());
        var query = new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = options.ClientId!.Trim(),
            ["redirect_uri"] = redirectUri,
            ["scope"] = ScopesOf(options),
            ["state"] = start.State,
            ["nonce"] = start.Nonce,
            ["code_challenge"] = Challenge(start.Verifier),
            ["code_challenge_method"] = "S256",
        };
        var separator = string.IsNullOrEmpty(provider.AuthorizationEndpoint.Query) ? "?" : "&";
        var url =
            provider.AuthorizationEndpoint.AbsoluteUri
            + separator
            + string.Join('&', query.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
        return start with { AuthorizationUrl = new Uri(url) };
    }

    /// <summary>The person the provider signed in, once the code is exchanged and every check passed.</summary>
    /// <param name="options">The settings.</param>
    /// <param name="pending">The sign-in the provider answers (its nonce, verifier and redirect address).</param>
    /// <param name="code">The code the browser brought back.</param>
    /// <param name="cancellationToken">Stops the calls.</param>
    /// <exception cref="SingleSignOnException">Refused, or the provider can't be used.</exception>
    public async Task<OidcIdentity> CompleteAsync(
        SingleSignOnOptions options,
        PendingOidcSignIn pending,
        string code,
        CancellationToken cancellationToken
    )
    {
        var provider = await client.DiscoverAsync(options, fresh: false, cancellationToken);
        var request = new TokenRequest(code, pending.Verifier, pending.RedirectUri, secret.Of(options));
        var (idToken, accessToken) = await client.RedeemAsync(options, provider, request, cancellationToken);
        var keys = await KeysForAsync(options, provider, idToken, cancellationToken);
        using var claims = await IdTokens.ValidateAsync(
            idToken,
            new IdTokenCheck(provider.Issuer, options.ClientId!.Trim(), pending.Nonce, keys)
        );
        using var userInfo = accessToken is null
            ? null
            : await client.UserInfoAsync(options, provider, accessToken, cancellationToken);
        return OidcClaims.IdentityOf(provider.Issuer, claims.RootElement, userInfo?.RootElement, options.GroupsClaim);
    }

    /// <summary>
    /// The provider's keys, fetched again once when the token names a key they don't hold (the provider rotated them).
    /// </summary>
    private async Task<JsonWebKeySet> KeysForAsync(
        SingleSignOnOptions options,
        OidcProvider provider,
        string idToken,
        CancellationToken cancellationToken
    )
    {
        var keys = await client.KeysAsync(options, provider, refresh: false, cancellationToken);
        string? kid;
        try
        {
            kid = new JsonWebToken(idToken).Kid;
        }
        catch (ArgumentException)
        {
            throw new SingleSignOnException(SingleSignOnError.Refused, "The provider's ID token is malformed.");
        }
        return kid is null || keys.Keys.Any(k => k.Kid == kid)
            ? keys
            : await client.KeysAsync(options, provider, refresh: true, cancellationToken);
    }

    /// <summary>The scopes asked, <c>openid</c> first and always.</summary>
    internal static string ScopesOf(SingleSignOnOptions options) =>
        string.Join(
            ' ',
            new[] { "openid" }
                .Concat((options.Scopes ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Distinct(StringComparer.Ordinal)
        );

    /// <summary>The S256 challenge of a verifier (RFC 7636 §4.2).</summary>
    internal static string Challenge(string verifier) =>
        Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    /// <summary>32 random bytes, base64url: a state, nonce or verifier (43 characters, as RFC 7636 asks).</summary>
    private static string Random() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
}
