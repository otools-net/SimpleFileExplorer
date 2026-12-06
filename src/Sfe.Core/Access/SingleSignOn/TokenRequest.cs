namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>What the code's exchange sends (<see cref="OidcClient.RedeemAsync"/>).</summary>
/// <param name="Code">The code the provider gave the browser.</param>
/// <param name="Verifier">The PKCE verifier of the sign-in, kept on the server.</param>
/// <param name="RedirectUri">The redirect address the sign-in started with (the provider compares them).</param>
/// <param name="Secret">The client secret; null for a public client.</param>
public sealed record TokenRequest(string Code, string Verifier, string RedirectUri, string? Secret);
