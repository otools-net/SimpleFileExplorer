namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>
/// WebAuthn's signature counter (§6.1.1): an authenticator that keeps one adds to it at each signature, so a value not
/// above the last one seen means a copy of the credential may be in use somewhere. Synced passkeys keep none and
/// always send 0.
/// </summary>
public static class SignCounters
{
    /// <summary>What <paramref name="received"/> says after <paramref name="stored"/>.</summary>
    public static SignCounterCheck Check(long stored, uint received) =>
        received switch
        {
            0 when stored == 0 => SignCounterCheck.Fine,
            // A counter that falls back to 0 is taken (passkeys synced later count no more), and logged.
            0 => SignCounterCheck.BackToZero,
            _ when received > stored => SignCounterCheck.Fine,
            _ => SignCounterCheck.WentBack,
        };
}
