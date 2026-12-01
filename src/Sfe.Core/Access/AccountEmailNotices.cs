using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The messages about an account's e-mail address: the code confirming one the account gave for itself (plan 2.3),
/// and the notice to the address it had when it changes (plan D6): whoever could read that mailbox learns that resets
/// go elsewhere now, and can ask why. The new address is never named in a notice (the old mailbox may no longer be the
/// account's).
/// </summary>
public static class AccountEmailNotices
{
    public const string ChangedSubject = "SFE: the e-mail address of your account was changed";

    public const string CodeSubject = "SFE: confirm your e-mail address";

    /// <summary>The code confirming <paramref name="pending"/>'s address for <paramref name="account"/>.</summary>
    public static OutgoingMail ConfirmationCode(PendingEmail pending, UserInfo account) =>
        new(
            pending.Address,
            account.DisplayName ?? account.UserName,
            CodeSubject,
            $"To use this address for the SFE account “{account.UserName}”, type this code on "
                + "My account › E-mail:"
                + $"\r\n\r\n    {pending.Code}\r\n\r\n"
                + $"The code works for {(int)EmailConfirmations.Lifetime.TotalMinutes} minutes. If you didn't ask "
                + "for this code, ignore this message: SFE won't use this address.\r\n"
        );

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
