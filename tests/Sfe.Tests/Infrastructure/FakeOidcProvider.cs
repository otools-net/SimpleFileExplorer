using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// An OpenID Connect provider in the test process (given to SFE as <c>OutboundPolicy</c>'s transport): discovery, JWKS,
/// token and user info endpoints, ID tokens signed RS256 with a test key. A test "signs a person in" with
/// <see cref="Authorize"/> on the authorization address SFE sent the browser to, and gets the code the browser would
/// bring back; <see cref="TokenTweaks"/> make the tokens wrong in one way each.
/// </summary>
public sealed class FakeOidcProvider : HttpMessageHandler
{
    public const string Issuer = "https://idp.test";
    public const string ClientId = "sfe-client";
    public const string Secret = "fake-client-secret";

    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "key-1" };
    private readonly ConcurrentDictionary<string, Grant> _codes = new();
    private readonly ConcurrentDictionary<string, FakePerson> _accessTokens = new();

    /// <summary>A key the provider doesn't publish (a forged token).</summary>
    public RsaSecurityKey ForeignKey { get; } = new(RSA.Create(2048)) { KeyId = "key-1" };

    /// <summary>The issuer the discovery document names (another one: a mix-up).</summary>
    public string DiscoveryIssuer { get; set; } = Issuer;

    /// <summary>The token requests received, as their forms (and <c>authorization</c> for the header).</summary>
    public ConcurrentQueue<Dictionary<string, string>> TokenRequests { get; } = new();

    /// <summary>
    /// The code for <paramref name="person"/> answering the sign-in SFE started (its nonce, challenge, redirect).
    /// </summary>
    public string Authorize(Uri authorizationUrl, FakePerson person, TokenTweaks? tweaks = null)
    {
        var query = QueryHelpers.ParseQuery(authorizationUrl.Query);
        Assert.AreEqual(ClientId, query["client_id"].ToString());
        Assert.AreEqual("code", query["response_type"].ToString());
        Assert.AreEqual("S256", query["code_challenge_method"].ToString());
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        _codes[code] = new Grant(
            person,
            query["nonce"].ToString(),
            query["code_challenge"].ToString(),
            query["redirect_uri"].ToString(),
            tweaks ?? new TokenTweaks()
        );
        return code;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var path = request.RequestUri!.AbsolutePath;
        return path switch
        {
            "/.well-known/openid-configuration" => Json(Discovery()),
            "/jwks" => Json(Keys()),
            "/token" => await TokenAsync(request, cancellationToken),
            "/userinfo" => UserInfo(request),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private object Discovery() =>
        new Dictionary<string, object>
        {
            ["issuer"] = DiscoveryIssuer,
            ["authorization_endpoint"] = Issuer + "/authorize",
            ["token_endpoint"] = Issuer + "/token",
            ["jwks_uri"] = Issuer + "/jwks",
            ["userinfo_endpoint"] = Issuer + "/userinfo",
            ["response_types_supported"] = new[] { "code" },
            ["code_challenge_methods_supported"] = new[] { "S256" },
            ["token_endpoint_auth_methods_supported"] = new[] { "client_secret_basic", "client_secret_post" },
        };

    private object Keys()
    {
        var parameters = _key.Rsa.ExportParameters(false);
        return new
        {
            keys = new[]
            {
                new
                {
                    kty = "RSA",
                    use = "sig",
                    alg = "RS256",
                    kid = _key.KeyId,
                    n = Base64UrlEncoder.Encode(parameters.Modulus),
                    e = Base64UrlEncoder.Encode(parameters.Exponent),
                },
            },
        };
    }

    private async Task<HttpResponseMessage> TokenAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var form = QueryHelpers
            .ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken))
            .ToDictionary(p => p.Key, p => p.Value.ToString());
        form["authorization"] = request.Headers.Authorization?.ToString() ?? string.Empty;
        TokenRequests.Enqueue(form);
        if (!_codes.TryRemove(form.GetValueOrDefault("code") ?? string.Empty, out var grant))
            return Json(new { error = "invalid_grant" }, HttpStatusCode.BadRequest);
        var challenge = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"])));
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ClientId}:{Secret}"));
        if (
            challenge != grant.Challenge
            || form["redirect_uri"] != grant.RedirectUri
            || request.Headers.Authorization?.ToString() != $"Basic {basic}"
        )
        {
            return Json(new { error = "invalid_grant" }, HttpStatusCode.BadRequest);
        }
        var accessToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        _accessTokens[accessToken] = grant.Person;
        return Json(
            new
            {
                id_token = IdToken(grant),
                access_token = accessToken,
                token_type = "Bearer",
            }
        );
    }

    /// <summary>
    /// The person of the access token: their user name and display name only (the rest is in the ID token).
    /// </summary>
    private HttpResponseMessage UserInfo(HttpRequestMessage request)
    {
        if (!_accessTokens.TryGetValue(request.Headers.Authorization?.Parameter ?? string.Empty, out var person))
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        var claims = new Dictionary<string, object> { ["sub"] = person.Subject };
        if (person.Name is { } name)
            claims["name"] = name;
        return Json(claims);
    }

    private string IdToken(Grant grant)
    {
        var tweaks = grant.Tweaks;
        if (tweaks.Unsigned)
            return Unsigned(grant);
        var now = DateTime.UtcNow + tweaks.Shift;
        var claims = ClaimsOf(grant);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = tweaks.Issuer ?? Issuer,
            Audience = tweaks.Audience ?? ClientId,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            Claims = claims,
            SigningCredentials = new SigningCredentials(tweaks.Key ?? _key, SecurityAlgorithms.RsaSha256),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }

    private static Dictionary<string, object> ClaimsOf(Grant grant)
    {
        var person = grant.Person;
        var claims = new Dictionary<string, object>
        {
            ["sub"] = person.Subject,
            ["nonce"] = grant.Tweaks.Nonce ?? grant.Nonce,
            ["email_verified"] = person.EmailVerified,
        };
        if (person.Email is { } email)
            claims["email"] = email;
        if (person.UserName is { } userName)
            claims["preferred_username"] = userName;
        if (person.Name is { } name)
            claims["name"] = name;
        if (person.Groups is { } groups)
            claims["groups"] = groups;
        return claims;
    }

    /// <summary>A token with <c>alg: none</c> and no signature.</summary>
    private static string Unsigned(Grant grant)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var claims = ClaimsOf(grant);
        claims["iss"] = Issuer;
        claims["aud"] = ClientId;
        claims["iat"] = now;
        claims["exp"] = now + 300;
        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        return $"{header}.{Base64UrlEncoder.Encode(JsonSerializer.Serialize(claims))}.";
    }

    private static HttpResponseMessage Json(object body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(body),
                Encoding.UTF8,
                new MediaTypeHeaderValue("application/json")
            ),
        };

    private sealed record Grant(
        FakePerson Person,
        string Nonce,
        string Challenge,
        string RedirectUri,
        TokenTweaks Tweaks
    );
}
