namespace Otools.Net.Sfe.Core.Access.SigningIn;

/// <summary>What a directory answered to a password (<see cref="DirectoryResult"/>).</summary>
public enum DirectoryStatus
{
    /// <summary>The password is right.</summary>
    Ok,

    /// <summary>The account is not in this directory: ask the next one.</summary>
    Unknown,

    /// <summary>The account is there but the password is wrong.</summary>
    Invalid,

    /// <summary>Too many failed sign-ins: refused until <see cref="DirectoryResult.LockedUntil"/>.</summary>
    LockedOut,
}
