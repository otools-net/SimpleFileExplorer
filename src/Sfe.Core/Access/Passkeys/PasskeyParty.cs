namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>
/// The site passkeys are made for and used at (WebAuthn's Relying Party): its RP ID, a domain
/// (<c>files.example.com</c>, or <c>localhost</c>), and the one origin its pages are opened at
/// (<c>https://files.example.com</c>). Taken from the server's public address, never from a request's Host header
/// (agents/docs/features/passkeys.md).
/// </summary>
/// <param name="RpId">The domain the passkeys belong to.</param>
/// <param name="Origin">The origin the browser must report: scheme, host and port when not the default.</param>
public sealed record PasskeyParty(string RpId, string Origin);
