using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// What follows a change of an account's e-mail address, by an administrator (plan 2.2) or the account itself (2.3):
/// a security line (the address receives password resets, so setting it is a way into the account), and a notice to
/// the address it had when that one was confirmed (<see cref="AccountEmailNotices"/>). Queued, never waited for.
/// </summary>
internal static class AccountEmailChanges
{
    /// <summary>
    /// Reports the change from <paramref name="before"/> to <paramref name="after"/>, if any, made by
    /// <paramref name="actor"/>: an administrator unless <paramref name="byAdministrator"/> is false.
    /// </summary>
    public static void Report(
        HttpContext context,
        UserInfo before,
        UserInfo after,
        string? actor,
        bool byAdministrator = true
    )
    {
        if (string.Equals(before.Email, after.Email, StringComparison.OrdinalIgnoreCase))
            return;
        var change =
            after.Email is null ? "removed"
            : before.Email is null ? "set"
            : "changed";
        context
            .RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(AccountEmailChanges))
            .LogSecurityWarning(
                "E-mail address of account {Account} {Change} by {Actor}",
                after.UserName,
                change,
                actor
            );
        if (before is { Email: { } old, EmailConfirmed: not null })
        {
            context
                .RequestServices.GetRequiredService<MailQueue>()
                .Enqueue(AccountEmailNotices.Changed(old, before, after.Email is null, byAdministrator));
        }
    }
}
