namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>A sign-in waiting for the person to come back from the provider, kept on the server only.</summary>
/// <param name="State">The random state the provider gives back.</param>
/// <param name="Nonce">The random value the ID token must carry.</param>
/// <param name="Verifier">The PKCE verifier.</param>
/// <param name="RedirectUri">The redirect address it started with.</param>
/// <param name="ReturnPath">Where the app opens once signed in: a path of the app (checked when it started).</param>
/// <param name="Remember">Keep the session after the browser closes.</param>
/// <param name="Expires">When it stops waiting.</param>
public sealed record PendingOidcSignIn(
    string State,
    string Nonce,
    string Verifier,
    string RedirectUri,
    string ReturnPath,
    bool Remember,
    DateTimeOffset Expires
);
