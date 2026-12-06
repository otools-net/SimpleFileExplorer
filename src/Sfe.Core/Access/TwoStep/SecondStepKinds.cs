namespace Otools.Net.Sfe.Core.Access.TwoStep;

/// <summary>The ways an account answers its second step (<see cref="SecondStepWays"/>).</summary>
/// <param name="Code">An authenticator app's code (with its recovery codes).</param>
/// <param name="Passkey">One of its passkeys.</param>
public sealed record SecondStepKinds(bool Code, bool Passkey)
{
    /// <summary>The second step is on.</summary>
    public bool Any => Code || Passkey;
}
