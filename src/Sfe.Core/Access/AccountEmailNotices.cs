using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The messages telling an account that its e-mail address changed, sent to the address it had (plan D6): whoever
/// could read that mailbox learns that resets go elsewhere now, and can ask why. The new address is never named in
/// them (the old mailbox may no longer be the account's).
/// </summary>
public static class AccountEmailNotices
{
    public const string ChangedSubject = "SFE: the e-mail address of your account was changed";

    /// <summary>
    /// The notice to <paramref name="oldAddress"/> about <paramref name="account"/>; <paramref name="removed"/> when
    /// the account has no address left, <paramref name="byAdministrator"/> when someone else changed it.
    /// </summary>
    public static OutgoingMail Changed(string oldAddress, UserInfo account, bool removed, bool byAdministrator)
    {
        var what = removed ? "removed" : "changed";
        var who = byAdministrator ? " by an administrator" : string.Empty;
        return new(
            oldAddress,
            account.DisplayName ?? account.UserName,
            ChangedSubject,
            $"The e-mail address of the SFE account “{account.UserName}” was {what}{who}. This address will no "
                + "longer receive messages about the account, such as password resets.\r\n\r\n"
                + "If you didn't expect this, tell the server's administrator.\r\n"
        );
    }
}
