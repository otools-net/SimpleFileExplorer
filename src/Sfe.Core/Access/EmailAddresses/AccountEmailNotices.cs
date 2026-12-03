using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Core.Access.EmailAddresses;

/// <summary>
/// The messages about an account's e-mail address: the code confirming one the account gave for itself (plan 2.3),
/// and the notice to the address it had when it changes (plan D6): whoever could read that mailbox learns that resets
/// go elsewhere now, and can ask why. The new address is never named in a notice (the old mailbox may no longer be the
/// account's).
/// </summary>
public static class AccountEmailNotices
{
    /// <summary>The subject of the mail telling the old address that the account's address changed.</summary>
    public const string ChangedSubject = "SFE: the e-mail address of your account was changed";

    /// <summary>The subject of the mail carrying the code that confirms an address.</summary>
    public const string CodeSubject = "SFE: confirm your e-mail address";

    /// <summary>The subject of the mail carrying a password reset.</summary>
    public const string ResetSubject = "SFE: reset your password";

    /// <summary>The subject of the mail telling that the password changed.</summary>
    public const string PasswordChangedSubject = "SFE: your password was changed";

    /// <summary>The subject of the mail telling that the second step was reset.</summary>
    public const string SecondStepResetSubject = "SFE: your second step at sign-in was reset";

    /// <summary>The notice that an administrator set <paramref name="account"/>'s password.</summary>
    public static OutgoingMail PasswordSetByAdministrator(string to, UserInfo account) =>
        new(
            to,
            account.DisplayName ?? account.UserName,
            PasswordChangedSubject,
            $"An administrator set a new password for the SFE account “{account.UserName}”. The account was signed "
                + "out everywhere."
                + (account.PasswordChangeAsked is null ? "" : " You will choose your own password at the next sign-in.")
                + "\r\n\r\nIf you didn't expect this, ask the server's administrator why.\r\n"
        );

    /// <summary>
    /// The notice that an administrator reset <paramref name="account"/>'s second step at sign-in;
    /// <paramref name="askedNew"/> when it must set up a new one.
    /// </summary>
    public static OutgoingMail SecondStepReset(string to, UserInfo account, bool askedNew) =>
        new(
            to,
            account.DisplayName ?? account.UserName,
            SecondStepResetSubject,
            $"An administrator reset the second step at sign-in of the SFE account “{account.UserName}”. "
                + (
                    askedNew
                        ? "You will set up a new one at the next sign-in."
                        : "The password alone signs the account in now."
                )
                + "\r\n\r\nIf you didn't expect this, ask the server's administrator why.\r\n"
        );

    /// <summary>
    /// The notice that <paramref name="account"/>'s password was set with a code mailed to <paramref name="to"/>.
    /// </summary>
    public static OutgoingMail PasswordResetDone(string to, UserInfo account) =>
        new(
            to,
            account.DisplayName ?? account.UserName,
            PasswordChangedSubject,
            $"The password of the SFE account “{account.UserName}” was changed with a code that SFE sent to this "
                + "address. The account was signed out everywhere.\r\n\r\n"
                + "If you didn't do this, tell the server's administrator.\r\n"
        );

    /// <summary>
    /// The code resetting the password of <paramref name="code"/>'s account, mailed to <paramref name="to"/>, with a
    /// link to the page that takes it when <paramref name="link"/> is given.
    /// </summary>
    public static OutgoingMail PasswordReset(string to, string? displayName, ResetCode code, string? link = null) =>
        new(
            to,
            displayName ?? code.UserName,
            ResetSubject,
            $"Someone asked to reset the password of the SFE account “{code.UserName}”. To choose a new password, "
                + "type this code on the sign-in page:"
                + $"\r\n\r\n    {code.Code}\r\n\r\n"
                + (link is null ? "" : $"You can also open this link instead:\r\n\r\n    {link}\r\n\r\n")
                + $"The code works once, for {(int)MailResets.Lifetime.TotalMinutes} minutes. If you didn't ask for "
                + "it, ignore this message: your password stays as it is.\r\n"
        );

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
