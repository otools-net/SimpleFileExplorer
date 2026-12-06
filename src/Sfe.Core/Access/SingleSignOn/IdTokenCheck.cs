using Microsoft.IdentityModel.Tokens;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>What an ID token must match (<see cref="IdTokens.ValidateAsync"/>).</summary>
/// <param name="Issuer">The issuer of the provider's discovery document.</param>
/// <param name="ClientId">SFE's client id at the provider.</param>
/// <param name="Nonce">The nonce the sign-in started with.</param>
/// <param name="Keys">The provider's signing keys.</param>
public sealed record IdTokenCheck(string Issuer, string ClientId, string Nonce, JsonWebKeySet Keys);
