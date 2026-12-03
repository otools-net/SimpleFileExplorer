using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access;

/// <param name="Id">The library's id.</param>
/// <param name="Slug">Short name, unique: names its index and cache folders, and comes first in its links.</param>
/// <param name="Name">Its name, shown to users.</param>
/// <param name="GuestAccess">Visitors without an account may browse it, with the rights of its Guests group.</param>
/// <param name="IsDefault">The library of the configuration, made on the first start: it can't be deleted.</param>
/// <param name="Disabled">Turned off by a server administrator: nobody can open it.</param>
/// <param name="Root">Full path of the root folder; null for the first library (it follows <c>Sfe:Root</c>).</param>
/// <param name="DisabledRights">Rights nobody gets in this library (<see cref="TenantDisabledRight"/>).</param>
/// <param name="ConnectionString">Its index's own connection string; null = the server's (never sent to the web
/// client).</param>
public sealed record TenantInfo(
    int Id,
    string Slug,
    string Name,
    bool GuestAccess,
    bool IsDefault,
    bool Disabled,
    string? Root,
    IReadOnlyList<string> DisabledRights,
    string? ConnectionString = null
);

/// <summary>A group an account belongs to.</summary>
/// <param name="TenantId">The library of the group.</param>
/// <param name="GroupId">The group.</param>
/// <param name="Group">The group's name.</param>
public sealed record MembershipInfo(int TenantId, int GroupId, string Group);

/// <param name="Id">The account's id.</param>
/// <param name="UserName">The name signed in with.</param>
/// <param name="DisplayName">The name shown instead of the user name; null when it has none.</param>
/// <param name="Source"><c>local</c>, or the directory the account comes from (its password is checked there).</param>
/// <param name="Kind">A user or a guest.</param>
/// <param name="IsServerAdmin">Every right in every library, and the server's own.</param>
/// <param name="Disabled">Kept, but it cannot sign in.</param>
/// <param name="LockedOut">Too many failed sign-ins: locked until a while has passed or an administrator unlocks
/// it.</param>
/// <param name="Created">When it was made.</param>
/// <param name="LastSignIn">When it last signed in; null: never.</param>
/// <param name="Groups">The groups it belongs to, in every library (or the libraries the list is for).</param>
/// <param name="Email">The account's e-mail address; null when it has none.</param>
/// <param name="EmailConfirmed">When the address was confirmed (set by an administrator, or confirmed by the account
/// with a code mailed to it); null while it isn't: it then receives no password reset.</param>
/// <param name="PasswordChangeAsked">When an administrator asked for a new password at the next sign-in; null when
/// none is asked (or the account changed it since).</param>
/// <param name="SecondStepAsked">When an administrator who reset the account's second step asked it to set up a new
/// one; null when none is asked (or it did since).</param>
public sealed record UserInfo(
    int Id,
    string UserName,
    string? DisplayName,
    string Source,
    UserKind Kind,
    bool IsServerAdmin,
    bool Disabled,
    bool LockedOut,
    DateTime Created,
    DateTime? LastSignIn,
    IReadOnlyList<MembershipInfo> Groups,
    string? Email = null,
    DateTime? EmailConfirmed = null,
    DateTime? PasswordChangeAsked = null,
    DateTime? SecondStepAsked = null
);

/// <param name="Id">The group's id.</param>
/// <param name="TenantId">The library the group is in.</param>
/// <param name="Name">Its name, unique in its library.</param>
/// <param name="BuiltIn">Which built-in group it is; null for a group made by hand.</param>
/// <param name="ExternalName">The directory group whose members belong to it; null: members added by hand.</param>
/// <param name="Rights">The rights it grants in its library.</param>
/// <param name="MemberIds">Its accounts.</param>
/// <param name="HomeFolder">The home folder of its members who chose none (`{user}`: the account's name); null for
/// none.</param>
public sealed record GroupInfo(
    int Id,
    int TenantId,
    string Name,
    BuiltInGroup? BuiltIn,
    string? ExternalName,
    IReadOnlyList<string> Rights,
    IReadOnlyList<int> MemberIds,
    string? HomeFolder = null
);

/// <param name="UserName">The name signed in with, unique whatever the case.</param>
/// <param name="DisplayName">The name shown instead of the user name; null or empty for none.</param>
/// <param name="Password">Required for a new local account; null keeps the current one.</param>
/// <param name="Kind">A user or a guest.</param>
/// <param name="IsServerAdmin">Every right in every library, and the server's own.</param>
/// <param name="Disabled">Kept, but it cannot sign in.</param>
/// <param name="GroupIds">The account's groups, replacing those it had in the libraries the change covers; null keeps
/// them.</param>
/// <param name="Unlock">Clears a lock left by failed sign-ins.</param>
/// <param name="Email">The account's e-mail address, confirmed at once (set by an administrator); empty removes it;
/// null keeps the current one.</param>
/// <param name="AskPasswordChange">With <paramref name="Password"/>: the account must choose its own password at the
/// next sign-in (plan 4.1). A password set without it asks for nothing; a guest account is never asked.</param>
public sealed record UserInput(
    string? UserName,
    string? DisplayName = null,
    string? Password = null,
    UserKind Kind = UserKind.User,
    bool IsServerAdmin = false,
    bool Disabled = false,
    IReadOnlyList<int>? GroupIds = null,
    bool Unlock = false,
    string? Email = null,
    bool AskPasswordChange = false
);

/// <param name="Name">Its name, unique in its library.</param>
/// <param name="ExternalName">A directory group whose members belong to it, synchronised at their sign-ins; null or
/// empty for none.</param>
/// <param name="Rights">The group's rights, replacing its current ones; null keeps them.</param>
/// <param name="MemberIds">The group's members, replacing its current ones; null keeps them.</param>
/// <param name="HomeFolder">The home folder of its members who chose none, relative to the space's root (`{user}`
/// stands for the account's name, e.g. `Homes/{user}`); empty for none; null keeps the current one.</param>
public sealed record GroupInput(
    string? Name,
    string? ExternalName = null,
    IReadOnlyList<string>? Rights = null,
    IReadOnlyList<int>? MemberIds = null,
    string? HomeFolder = null
);

/// <param name="Name">Its name, shown to users.</param>
/// <param name="Slug">Short name for its index and caches; made from the name when empty. Fixed once created.</param>
/// <param name="Root">Root folder (full path, inside the folders spaces may use); ignored for the first
/// library.</param>
/// <param name="GuestAccess">Visitors without an account may browse it, with the rights of its Guests group.</param>
/// <param name="Disabled">Turned off: nobody can open it (never the first library).</param>
/// <param name="DisabledRights">Rights nobody gets in this library; null keeps the current ones.</param>
public sealed record TenantInput(
    string? Name,
    string? Slug = null,
    string? Root = null,
    bool GuestAccess = false,
    bool Disabled = false,
    IReadOnlyList<string>? DisabledRights = null
);

/// <summary>
/// What a request needs to know about the signed-in account (cached, see
/// <see cref="AccessService.GetSessionUserAsync"/>).
/// </summary>
public sealed record SessionUser(
    int Id,
    string UserName,
    string? DisplayName,
    string Source,
    UserKind Kind,
    bool IsServerAdmin,
    bool Disabled,
    string SecurityStamp,
    bool PasswordChangeRequired = false,
    bool SecondStepAsked = false
)
{
    /// <summary>A guest account.</summary>
    public bool IsGuest => Kind == UserKind.Guest;

    /// <summary>An account of the local directory (not LDAP or another directory).</summary>
    public bool IsLocal => Source == UserAccount.LocalSource;
}

/// <summary>How a change to accounts, groups or libraries ended.</summary>
public enum AccessStatus
{
    /// <summary>Done.</summary>
    Ok,

    /// <summary>Refused: a value is wrong (see the errors).</summary>
    Invalid,

    /// <summary>Nothing of that id.</summary>
    NotFound,

    /// <summary>
    /// The change would break something (the last administrator, a built-in group...): see the problem.
    /// </summary>
    Conflict,
}

/// <summary>How a change to accounts, groups or libraries ended, with its result.</summary>
/// <param name="Status">Done, or why not.</param>
/// <param name="Value">The result, when done.</param>
/// <param name="Errors">The wrong values, by field (<see cref="AccessStatus.Invalid"/>).</param>
/// <param name="Problem">What the change would break (<see cref="AccessStatus.Conflict"/>).</param>
public sealed record AccessResult<T>(
    AccessStatus Status,
    T? Value = default,
    Dictionary<string, string[]>? Errors = null,
    string? Problem = null
)
{
    /// <summary>Done, with its result.</summary>
    public static AccessResult<T> Ok(T value) => new(AccessStatus.Ok, value);

    /// <summary>Refused for one wrong value: <paramref name="key"/> says which.</summary>
    public static AccessResult<T> Invalid(string key, string message) =>
        new(AccessStatus.Invalid, Errors: new() { [key] = [message] });

    /// <summary>Nothing of that id.</summary>
    public static AccessResult<T> Missing() => new(AccessStatus.NotFound);

    /// <summary>Refused: the change would break what <paramref name="problem"/> says.</summary>
    public static AccessResult<T> Conflict(string problem) => new(AccessStatus.Conflict, Problem: problem);

    /// <summary>The same failure, for another kind of value.</summary>
    public AccessResult<TOther> As<TOther>() => new(Status, default, Errors, Problem);
}
