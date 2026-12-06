using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// Checks an ID token (OpenID Connect Core 1.0 §3.1.3.7): its signature against the provider's keys (asymmetric
/// algorithms only, never <c>none</c> nor HMAC), its issuer (the discovery document's), its audience (the client id,
/// and <c>azp</c> when there), its lifetime with <see cref="ClockSkew"/>, its nonce (the sign-in's) and its subject.
/// The cryptography is <see cref="JsonWebTokenHandler"/>'s.
/// </summary>
public static class IdTokens
{
    /// <summary>How far the provider's clock may be from the server's.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(2);

    /// <summary>The signing algorithms taken (RFC 7518): RSA, RSA-PSS and ECDSA.</summary>
    public static readonly IReadOnlyList<string> Algorithms =
    [
        "RS256",
        "RS384",
        "RS512",
        "PS256",
        "PS384",
        "PS512",
        "ES256",
        "ES384",
        "ES512",
    ];

    /// <summary>The token's claims once every check passed.</summary>
    /// <param name="idToken">The ID token, as the token endpoint gave it.</param>
    /// <param name="check">What it must match.</param>
    /// <exception cref="SingleSignOnException"><see cref="SingleSignOnError.Refused"/>, with the failed
    /// check.</exception>
    public static async Task<JsonDocument> ValidateAsync(string idToken, IdTokenCheck check)
    {
        var parameters = new TokenValidationParameters
        {
            ValidIssuer = check.Issuer,
            ValidAudience = check.ClientId,
            IssuerSigningKeys = check.Keys.GetSigningKeys(),
            ValidAlgorithms = Algorithms,
            ClockSkew = ClockSkew,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            TryAllIssuerSigningKeys = true,
        };
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, parameters);
        if (!result.IsValid)
        {
            var reason =
                result.Exception is SecurityTokenSignatureKeyNotFoundException
                    ? "signed with a key the provider doesn't list"
                    : Reason(result.Exception);
            throw new SingleSignOnException(SingleSignOnError.Refused, $"The provider's ID token is {reason}.");
        }

        var token = (JsonWebToken)result.SecurityToken;
        var claims = JsonDocument.Parse(Base64UrlEncoder.Decode(token.EncodedPayload));
        try
        {
            CheckClaims(claims.RootElement, check);
            return claims;
        }
        catch
        {
            claims.Dispose();
            throw;
        }
    }

    /// <summary>The checks the handler doesn't make: <c>azp</c>, the nonce, the subject.</summary>
    private static void CheckClaims(JsonElement claims, IdTokenCheck check)
    {
        if (
            OidcClient.Text(claims, "azp") is { } party
            && !string.Equals(party, check.ClientId, StringComparison.Ordinal)
        )
        {
            throw Refused("for another client (azp)");
        }

        if (!string.Equals(OidcClient.Text(claims, "nonce"), check.Nonce, StringComparison.Ordinal))
            throw Refused("not this sign-in's (its nonce differs)");
        if (OidcClient.Text(claims, "sub") is not { Length: > 0 and <= Data.ExternalLogin.MaxSubjectLength })
            throw Refused("without a usable subject (sub)");
    }

    /// <summary>Why the handler refused the token, in a few words for the log.</summary>
    private static string Reason(Exception? error) =>
        error switch
        {
            SecurityTokenInvalidIssuerException => "from another issuer",
            SecurityTokenInvalidAudienceException => "for another client (aud)",
            SecurityTokenExpiredException => "expired",
            SecurityTokenNotYetValidException => "not valid yet",
            SecurityTokenInvalidAlgorithmException => "signed with an algorithm SFE doesn't take",
            SecurityTokenNoExpirationException => "without an expiry",
            SecurityTokenInvalidSignatureException => "badly signed",
            SecurityTokenMalformedException => "malformed",
            _ => "refused",
        };

    private static SingleSignOnException Refused(string reason) =>
        new(SingleSignOnError.Refused, $"The provider's ID token is {reason}.");
}
