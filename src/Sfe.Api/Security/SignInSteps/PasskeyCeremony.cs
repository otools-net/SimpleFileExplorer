namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>What a passkey's challenge was given for (<see cref="PendingPasskeys"/>).</summary>
public enum PasskeyCeremony
{
    /// <summary>A signed-in account adds a passkey (My account).</summary>
    Register,

    /// <summary>Someone signs in with a passkey, without a password.</summary>
    SignIn,

    /// <summary>An account whose password was right answers its second step with a passkey.</summary>
    SecondStep,
}
