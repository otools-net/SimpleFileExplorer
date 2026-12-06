namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>What SFE uses of a provider's discovery document (OpenID Connect Discovery 1.0, §3), checked.</summary>
/// <param name="Issuer">The issuer as the provider writes it: its ID tokens must name it exactly.</param>
/// <param name="AuthorizationEndpoint">Where the browser is sent to sign in.</param>
/// <param name="TokenEndpoint">Where the server exchanges the code.</param>
/// <param name="JwksUri">The provider's signing keys.</param>
/// <param name="UserInfoEndpoint">The person's claims with the access token; null when the provider has none.</param>
/// <param name="SecretInBody">
/// The provider takes the client secret in the request's body only (<c>client_secret_post</c> listed, not
/// <c>client_secret_basic</c>); otherwise HTTP Basic, the default of OpenID Connect.
/// </param>
public sealed record OidcProvider(
    string Issuer,
    Uri AuthorizationEndpoint,
    Uri TokenEndpoint,
    Uri JwksUri,
    Uri? UserInfoEndpoint,
    bool SecretInBody
);
