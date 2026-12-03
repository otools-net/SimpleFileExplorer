namespace Otools.Net.Sfe.Core.Access.Passwords;

/// <summary>A password about to be set, with what decides its rules.</summary>
/// <param name="Password">The password; null when none is set.</param>
/// <param name="UserName">The account's name, which the password may not be.</param>
/// <param name="ServerAdmin">The account is (or will be) a server administrator.</param>
/// <param name="GroupIds">Its groups (as they will be): one of a space's Administrators makes it an
/// administrator.</param>
internal sealed record PasswordCandidate(
    string? Password,
    string UserName,
    bool ServerAdmin,
    IReadOnlyCollection<int> GroupIds
);
