using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// The messages telling an account that an administrator changed its sign-in (plan 4.3): its password set, its second
/// step reset. Sent to its confirmed address only, queued, never waited for.
/// </summary>
internal static class AccountNotices
{
    public static void PasswordSet(HttpContext context, UserInfo account)
    {
        if (account is { Email: { } to, EmailConfirmed: not null })
            Queue(context).Enqueue(AccountEmailNotices.PasswordSetByAdministrator(to, account));
    }

    public static void SecondStepReset(HttpContext context, UserInfo account, bool askedNew)
    {
        if (account is { Email: { } to, EmailConfirmed: not null })
            Queue(context).Enqueue(AccountEmailNotices.SecondStepReset(to, account, askedNew));
    }

    private static MailQueue Queue(HttpContext context) => context.RequestServices.GetRequiredService<MailQueue>();
}
