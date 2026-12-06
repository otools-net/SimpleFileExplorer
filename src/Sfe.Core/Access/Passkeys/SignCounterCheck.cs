namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>What a passkey's signature counter says (<see cref="SignCounters"/>).</summary>
public enum SignCounterCheck
{
    /// <summary>Above the last one, or 0 as always.</summary>
    Fine,

    /// <summary>0 after a count: taken, but worth a line in the security log.</summary>
    BackToZero,

    /// <summary>Not above the last one: maybe a cloned authenticator; refused.</summary>
    WentBack,
}
