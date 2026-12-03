namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// The account's own e-mail address as My account › E-mail shows it.
/// </summary>
/// <param name="Email">Its address (set by an administrator, or confirmed with a code); null for none.</param>
/// <param name="Pending">An address waiting for the code mailed to it; nothing else goes to it until then.</param>
/// <param name="PendingUntil">When that code stops working.</param>
/// <param name="CanSet">A local account: one of a sign-in directory has its address set by an administrator.</param>
/// <param name="MailOn">The server can send e-mail (a code can be sent).</param>
public sealed record OwnEmailStatus(
    string? Email,
    string? Pending,
    DateTimeOffset? PendingUntil,
    bool CanSet,
    bool MailOn
);

/// <summary>A new address for one's account, with the current password typed again.</summary>
public sealed record OwnEmailInput(string? Email, string? Password);

/// <summary>The code mailed to the new address.</summary>
public sealed record OwnEmailCode(string? Code);

/// <summary>Removing one's address, with the current password typed again.</summary>
public sealed record OwnEmailRemoval(string? Password);
