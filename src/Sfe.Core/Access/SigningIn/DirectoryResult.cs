namespace Otools.Net.Sfe.Core.Access.SigningIn;

/// <summary>What a directory answered to a password.</summary>
/// <param name="Status">Accepted, or why not.</param>
/// <param name="User">The account, when accepted.</param>
/// <param name="LockedUntil">When a locked account may try again.</param>
public sealed record DirectoryResult(DirectoryStatus Status, DirectoryUser? User = null, DateTime? LockedUntil = null);
