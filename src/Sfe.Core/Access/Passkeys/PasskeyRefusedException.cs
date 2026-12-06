namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>A passkey's ceremony that doesn't pass a check of WebAuthn; the message says which, for the log.</summary>
public sealed class PasskeyRefusedException(string reason) : Exception(reason);
