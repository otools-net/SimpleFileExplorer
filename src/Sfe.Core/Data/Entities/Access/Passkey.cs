namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A passkey of an account (agents/docs/features/passkeys.md): a WebAuthn credential made by an authenticator (a phone,
/// a security key, the computer's own) whose public key signs the account in without a password, or answers the
/// second step after one. Only the public half is kept: the private key never leaves the authenticator.
/// </summary>
public sealed class Passkey
{
    /// <summary>The longest credential id taken (WebAuthn Level 3: 1023 bytes).</summary>
    public const int MaxCredentialIdLength = 1023;

    /// <summary>The longest public key taken (a COSE key; RSA 4096 is about 550 bytes).</summary>
    public const int MaxPublicKeyLength = 2048;

    /// <summary>The longest user handle (WebAuthn: 64 bytes).</summary>
    public const int MaxUserHandleLength = 64;

    /// <summary>The longest name an account gives one.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Its number, in My account's routes.</summary>
    public int Id { get; set; }

    /// <summary>The account it signs in.</summary>
    public int UserId { get; set; }

    /// <summary>
    /// SHA-256 of <see cref="CredentialId"/> (hex, lower case): unique, and compared by bytes on every database.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The authenticator's id of the credential.</summary>
    public byte[] CredentialId { get; set; } = [];

    /// <summary>The credential's public key, as the authenticator gave it (a COSE key).</summary>
    public byte[] PublicKey { get; set; } = [];

    /// <summary>
    /// The account's id given to the authenticator (random, the same for every passkey of the account): a passkey
    /// chosen without a name sends it back.
    /// </summary>
    public byte[] UserHandle { get; set; } = [];

    /// <summary>
    /// The authenticator's signature counter at its last use; 0 for those that keep none (synced passkeys).
    /// </summary>
    public long SignCount { get; set; }

    /// <summary>The name the account gave it ("Phone", "Security key").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The authenticator's model (AAGUID), as it said; null when it said nothing (all zeros).</summary>
    public Guid? Aaguid { get; set; }

    /// <summary>
    /// How the browser reaches the authenticator (<c>internal</c>, <c>hybrid</c>, <c>usb</c>…), comma-separated.
    /// </summary>
    public string? Transports { get; set; }

    /// <summary>When it was added.</summary>
    public DateTime Created { get; set; }

    /// <summary>When it last signed in; null: not since it was added.</summary>
    public DateTime? LastUsed { get; set; }
}
