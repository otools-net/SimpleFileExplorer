namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// Guests never get the rights that change anything (<see cref="Access.RightSets.RightDefinition.GuestAllowed"/>).
/// </summary>
public enum UserKind
{
    /// <summary>An account with the rights of its groups.</summary>
    User,

    /// <summary>An account with the rights of its groups that change nothing.</summary>
    Guest,
}
