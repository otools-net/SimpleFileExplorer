namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>What the browser sent back when a passkey signed a challenge (WebAuthn §5.2.2).</summary>
/// <param name="ClientDataJson">The browser's client data.</param>
/// <param name="AuthenticatorData">The authenticator's data.</param>
/// <param name="Signature">The signature of both.</param>
/// <param name="UserVerification">The authenticator must have verified its user (a sign-in without password).</param>
public sealed record PasskeyAssertion(
    byte[] ClientDataJson,
    byte[] AuthenticatorData,
    byte[] Signature,
    bool UserVerification
);
