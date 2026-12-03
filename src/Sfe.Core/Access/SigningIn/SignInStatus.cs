namespace Otools.Net.Sfe.Core.Access.SigningIn;

/// <summary>How a sign-in ended (<see cref="SignInResult"/>).</summary>
public enum SignInStatus
{
    /// <summary>Signed in.</summary>
    Ok,

    /// <summary>The name or the password is wrong.</summary>
    Invalid,

    /// <summary>Too many failed sign-ins: refused for a while.</summary>
    LockedOut,

    /// <summary>The account is disabled.</summary>
    Disabled,
}
