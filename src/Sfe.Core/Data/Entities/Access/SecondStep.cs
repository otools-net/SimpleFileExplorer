namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// An account's second step at sign-in (audit B3, plan 5.3): a TOTP secret shared with an authenticator app, protected
/// with the server's keys (as connections' credentials), the last time step taken (a code is never used twice) and
/// the hashes of its recovery codes (each once). On once <see cref="Confirmed"/>: a code was typed back.
/// </summary>
public sealed class SecondStep
{
    /// <summary>The account it protects: one second step per account.</summary>
    public int UserId { get; set; }

    /// <summary>
    /// The secret, protected (Data Protection): the keys aren't in a backup, nor is it readable without them.
    /// </summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>When it was set up.</summary>
    public DateTime Created { get; set; }

    /// <summary>When a code confirmed it: before, it is being set up and asked for nowhere.</summary>
    public DateTime? Confirmed { get; set; }

    /// <summary>The last time step a code was accepted for.</summary>
    public long? LastStep { get; set; }

    /// <summary>The SHA-256 of each recovery code not used yet, hexadecimal, comma-separated.</summary>
    public string RecoveryCodes { get; set; } = string.Empty;
}
