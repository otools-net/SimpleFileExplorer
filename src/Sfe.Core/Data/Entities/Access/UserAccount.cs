namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// An account, for the whole server: the libraries it reaches follow from its groups (<see cref="GroupMember"/>).
/// Local accounts have a password here; accounts of a directory (<see cref="Source"/> other than <c>local</c>, e.g.
/// LDAP) are checked there and recorded here on their first sign-in, with no password.
/// </summary>
public sealed class UserAccount
{
    /// <summary>The <see cref="Source"/> of accounts whose password SFE checks itself.</summary>
    public const string LocalSource = "local";

    /// <summary>The account's id.</summary>
    public int Id { get; set; }

    /// <summary>The name signed in with, unique whatever the case.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>The name shown instead of <see cref="UserName"/>; null: the user name is shown.</summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// The account's e-mail address (<see cref="Mail.MailAddresses.IsAddress"/>), for password resets and notices;
    /// null when it has none. Not unique: a family may share one.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// When <see cref="Email"/> was confirmed (set by an administrator, or by the account with a code mailed to it);
    /// null while it isn't. Only a confirmed address receives password resets.
    /// </summary>
    public DateTime? EmailConfirmed { get; set; }

    /// <summary>
    /// When an administrator who set the password asked for a new one at the next sign-in (plan 4.1); null when none
    /// is asked. Until the account changes it, its session reaches only what changes it (<c>PasswordChangeGuard</c>).
    /// </summary>
    public DateTime? PasswordChangeAsked { get; set; }

    /// <summary>
    /// When an administrator who reset the account's second step asked it to set up a new one at the next sign-in
    /// (plan 4.3); null when none is asked. Until it does, its session reaches only what sets one up
    /// (<c>SecondStepGuard</c>).
    /// </summary>
    public DateTime? SecondStepAsked { get; set; }

    /// <summary>Where the password is checked: <see cref="LocalSource"/> or a directory's name.</summary>
    public string Source { get; set; } = LocalSource;

    /// <summary>The directory's own id of the account (e.g. an LDAP object GUID); null for local accounts.</summary>
    public string? ExternalId { get; set; }

    /// <summary>PBKDF2 hash (<see cref="Access.Passwords.PasswordHashing"/>); null for directory accounts.</summary>
    public string? PasswordHash { get; set; }

    /// <summary>A user or a guest.</summary>
    public UserKind Kind { get; set; }

    /// <summary>Every right in every library, and the server's own (accounts, libraries, server settings).</summary>
    public bool IsServerAdmin { get; set; }

    /// <summary>Kept, but it cannot sign in.</summary>
    public bool Disabled { get; set; }

    /// <summary>
    /// Changes with the password or the account's status: sessions and links made before stop working.
    /// </summary>
    public string SecurityStamp { get; set; } = string.Empty;

    /// <summary>Wrong passwords in a row from every address; reaching the limit locks the account.</summary>
    public int FailedSignIns { get; set; }

    /// <summary>Until when its sign-ins are refused after too many wrong passwords; null when not locked.</summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>When it was made.</summary>
    public DateTime Created { get; set; }

    /// <summary>When it last signed in; null: never.</summary>
    public DateTime? LastSignIn { get; set; }

    /// <summary>The groups it belongs to, in every library.</summary>
    public List<GroupMember> Groups { get; set; } = [];
}
