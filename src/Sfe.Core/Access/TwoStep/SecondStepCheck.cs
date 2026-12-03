namespace Otools.Net.Sfe.Core.Access.TwoStep;

/// <summary>What a code typed at the second step was.</summary>
public enum SecondStepCheck
{
    /// <summary>Wrong, already used, or no second step to check.</summary>
    Wrong,

    /// <summary>The authenticator's code of now.</summary>
    Code,

    /// <summary>One of the recovery codes, now used up.</summary>
    RecoveryCode,
}
