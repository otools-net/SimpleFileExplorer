namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// A sign-in started (<see cref="OidcSignIns.BeginAsync"/>): where the browser goes, what the server keeps.
/// </summary>
/// <param name="AuthorizationUrl">The provider's sign-in page with the request.</param>
/// <param name="State">The random state binding the provider's answer to this sign-in.</param>
/// <param name="Nonce">The random value the ID token must carry.</param>
/// <param name="Verifier">The PKCE verifier, never sent to the browser.</param>
public sealed record OidcStart(Uri AuthorizationUrl, string State, string Nonce, string Verifier);
