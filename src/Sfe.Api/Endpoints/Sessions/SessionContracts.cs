using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <param name="Id">The account's id.</param>
/// <param name="UserName">The name it signs in with.</param>
/// <param name="DisplayName">The name shown; null when none was given.</param>
/// <param name="Kind">Local, or from a directory.</param>
/// <param name="IsServerAdmin">It administers the whole server.</param>
/// <param name="Local">A local account: its password can be changed here (a directory account's is changed in the
/// directory).</param>
public sealed record SessionAccount(
    int Id,
    string UserName,
    string? DisplayName,
    UserKind Kind,
    bool IsServerAdmin,
    bool Local
);

/// <summary>A library, as the session names it.</summary>
/// <param name="Id">The library's id.</param>
/// <param name="Slug">Its short name, in addresses.</param>
/// <param name="Name">Its name, shown.</param>
public sealed record SessionTenant(int Id, string Slug, string Name);

/// <param name="User">The signed-in account; null for a visitor without one.</param>
/// <param name="Tenant">The library the session works in.</param>
/// <param name="Tenants">The libraries the account can switch to.</param>
/// <param name="GuestTenants">Libraries open to visitors without an account (listed on the sign-in page).</param>
/// <param name="SetupRequired">No administrator yet: only the setup page works.</param>
/// <param name="SetupAvailable">The setup page can be used (also to recover an administrator,
/// <c>Sfe:Setup:Recover</c>).</param>
/// <param name="CanBrowse">The library can be browsed in this session (otherwise the client shows the sign-in
/// page).</param>
/// <param name="SecondStep">
/// Only in the answer of a sign-in whose password was right, for an account with a second step: the ticket to send
/// with its code to <c>POST session/second-step</c> (5 minutes). Nobody is signed in yet.
/// </param>
/// <param name="PasswordWeak">
/// Only in the answer of a sign-in: the password just typed would be refused as a new one (too short for this account,
/// among the commonest, its name). It still works; the client asks to change it.
/// </param>
/// <param name="PasswordChangeRequired">
/// The signed-in account must choose a new password first (an administrator asked for it): every route but the
/// session's, the configuration and the help answers 403 <c>password-change-required</c> until
/// <c>PUT session/password</c>.
/// </param>
/// <param name="SingleSignOn">
/// The sign-in page offers to sign in with the single sign-on provider: its name for the button (empty for a generic
/// one); null when it doesn't (<c>session/sso/start</c>).
/// </param>
/// <param name="PasswordResetByMail">
/// The server mails codes to reset a forgotten password (<c>POST session/password-reset</c>): the sign-in page offers
/// it. False: only the console recovery of a server administrator.
/// </param>
/// <param name="SecondStepCode">
/// Only with <paramref name="SecondStep"/>: the account answers it with an authenticator app's code (or a recovery
/// code).
/// </param>
/// <param name="SecondStepPasskey">
/// Only with <paramref name="SecondStep"/>: the account answers it with one of its passkeys
/// (<c>POST session/second-step/passkey/options</c>).
/// </param>
/// <param name="Passkeys">
/// The sign-in page offers to sign in with a passkey: some account has one, and passkeys work at this address
/// (<c>POST session/passkey/options</c>).
/// </param>
/// <param name="SignOutAddress">
/// Only in the answer of signing out of a session that a trusted proxy opened: the proxy's sign-out page, where the
/// browser goes next (the proxy would otherwise sign the person in again at once); null when none is set.
/// </param>
public sealed record SessionInfo(
    SessionAccount? User,
    SessionTenant? Tenant,
    IReadOnlyList<SessionTenant> Tenants,
    IReadOnlyList<SessionTenant> GuestTenants,
    bool SetupRequired,
    bool SetupAvailable,
    bool CanBrowse,
    bool PasswordWeak = false,
    string? SecondStep = null,
    bool PasswordResetByMail = false,
    bool PasswordChangeRequired = false,
    string? SingleSignOn = null,
    string? SignOutAddress = null,
    bool SecondStepCode = false,
    bool SecondStepPasskey = false,
    bool Passkeys = false
);

/// <summary>A sign-in with a name and a password.</summary>
/// <param name="UserName">The account's name.</param>
/// <param name="Password">Its password.</param>
/// <param name="Remember">Keep the session after the browser closes.</param>
public sealed record SignInRequest(string? UserName, string? Password, bool Remember = false);

/// <param name="Tenant">The library's short name (<see cref="SessionTenant.Slug"/>).</param>
public sealed record TenantChoice(string? Tenant);

/// <summary>A new password for the signed-in account.</summary>
/// <param name="Current">The password it has now.</param>
/// <param name="Password">The new one.</param>
public sealed record PasswordChange(string? Current, string? Password);

/// <summary>A server administrator's name to recover with a code shown in the server's console.</summary>
/// <param name="UserName">The account's name.</param>
public sealed record RecoveryRequest(string? UserName);

/// <param name="Minutes">How long a code works.</param>
public sealed record RecoveryRequested(int Minutes);

/// <summary>A name whose password is to be reset by e-mail (<c>POST session/password-reset</c>).</summary>
public sealed record PasswordResetRequest(string? UserName);

/// <summary>The same answer for every name: how long a code mailed works.</summary>
public sealed record PasswordResetRequested(int Minutes);

/// <summary>The code mailed to the account, and its new password.</summary>
public sealed record PasswordResetCompletion(string? UserName, string? Code, string? Password);

/// <param name="UserName">The account's name.</param>
/// <param name="Code">The code the server showed in its console (or its recovery file).</param>
/// <param name="Password">Its new password.</param>
/// <param name="Remember">Keep the session after the browser closes.</param>
public sealed record RecoveryCompletion(string? UserName, string? Code, string? Password, bool Remember = false);
