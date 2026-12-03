using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.SigningIn;

/// <summary>
/// Where accounts and passwords are checked. The local accounts are one (<see cref="LocalUserDirectory"/>); a
/// directory such as LDAP is another, registered next to it and named in <see cref="SecurityOptions.Directories"/>.
/// Whatever answers, rights, groups and preferences hang on the account's row in <see cref="AccessDbContext.Users"/>:
/// a directory account gets one on its first sign-in (<see cref="SignInService"/>).
/// </summary>
public interface IUserDirectory
{
    /// <summary>Name in <see cref="UserAccount.Source"/> and in <see cref="SecurityOptions.Directories"/>.</summary>
    string Source { get; }

    /// <param name="userName">The name typed.</param>
    /// <param name="password">The password typed.</param>
    /// <param name="knownDevice">
    /// The browser signed in to this account before (the API's known-device cookie): the account's lock doesn't refuse
    /// it, and its wrong passwords don't count towards locking the account (the API counts them per device).
    /// </param>
    /// <param name="cancellationToken">Stops the check.</param>
    Task<DirectoryResult> ValidateAsync(
        string userName,
        string password,
        bool knownDevice,
        CancellationToken cancellationToken
    );
}
