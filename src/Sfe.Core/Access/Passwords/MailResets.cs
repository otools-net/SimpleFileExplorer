using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Core.Access.Passwords;

/// <summary>
/// Password resets by e-mail (plan 3.1): a code mailed to the account's confirmed address sets a new password. Only
/// enabled local accounts with a confirmed address, as <see cref="MailOptions.ResetFor"/> allows (plan D5). A code
/// lives <see cref="Lifetime"/>, works once, and is tied to the account's security stamp: a password changed meanwhile
/// voids it. Asking answers nothing either way (the routes answer alike for every name, plan D2); the mail is queued.
/// A reset unlocks the account and renews its stamp (its sessions end, its known devices are forgotten) but never
/// skips its second step (plan D4). An administrator may also send the mail whatever ResetFor says, or make a code to
/// hand over (<see cref="HandOverAsync"/>, plan 4.2); <see cref="CompleteAsync"/> takes either kind.
/// </summary>
public sealed class MailResets(
    IDbContextFactory<AccessDbContext> dbFactory,
    AccessService accounts,
    ResetCodes codes,
    MailSending sending,
    MailQueue queue,
    SettingLayers layers,
    ILogger<MailResets> logger
)
{
    /// <summary>How long a password reset sent by mail stays valid.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    /// <summary>How long a code made by an administrator to hand over works: time to pass it on.</summary>
    public static readonly TimeSpan HandedLifetime = TimeSpan.FromHours(24);

    /// <summary>The server sends mail and lets some accounts reset their password by it.</summary>
    public bool IsOn => sending.IsOn && sending.Options.ResetFor != MailResetFor.Nobody;

    /// <summary>
    /// Mails a reset code to <paramref name="userName"/>'s address when the account may reset by mail: the same code
    /// again while it works. False when nothing was mailed (no such account, not allowed, mail off or the queue full):
    /// the caller answers the same either way.
    /// </summary>
    public async Task<bool> RequestAsync(string? userName, CancellationToken cancellationToken = default)
    {
        if (await FindAsync(userName, mayAsk: true, cancellationToken) is not { } user)
            return false;
        return Mail(user);
    }

    /// <summary>
    /// Mails a reset code to account <paramref name="userId"/>'s confirmed address, asked by an administrator: whatever
    /// <see cref="MailOptions.ResetFor"/> says (it is about the accounts asking themselves). False when the account is
    /// not an enabled local one with a confirmed address, or no mail can go.
    /// </summary>
    public async Task<bool> SendForAsync(int userId, CancellationToken cancellationToken = default)
    {
        if (!sending.IsOn || await AccountAsync(userId, cancellationToken) is not { EmailConfirmed: not null } user)
            return false;
        return Mail(user);
    }

    /// <summary>
    /// A code for account <paramref name="userId"/> that an administrator hands over (plan 4.2): it works once, for
    /// <see cref="HandedLifetime"/>, and stops if the password changes meanwhile; null when the account is not an
    /// enabled local one.
    /// </summary>
    public async Task<ResetCode?> HandOverAsync(int userId, CancellationToken cancellationToken = default) =>
        await AccountAsync(userId, cancellationToken) is { } user
            ? codes.Issue(ResetKind.Handed, user.Id, user.UserName, HandedLifetime, user.SecurityStamp).Code
            : null;

    private bool Mail(UserAccount user)
    {
        var (code, _) = codes.Issue(ResetKind.Mail, user.Id, user.UserName, Lifetime, user.SecurityStamp);
        var link = PublicAddresses.Link(
            layers.ServerLevel().PublicAddress,
            "reset",
            $"u={Uri.EscapeDataString(user.UserName)}&c={code.Code}"
        );
        return queue.Enqueue(AccountEmailNotices.PasswordReset(user.Email!, user.DisplayName, code, link));
    }

    /// <summary>
    /// Gives <paramref name="userName"/> the password <paramref name="password"/> with the code mailed to it or handed
    /// over: unlocks it and renews its security stamp. The code is used up only when the password is taken.
    /// </summary>
    public async Task<AccessResult<UserInfo>> CompleteAsync(
        string? userName,
        string? code,
        string? password,
        CancellationToken cancellationToken = default
    )
    {
        var user = await FindAsync(userName, mayAsk: false, cancellationToken);
        var pending = user is null
            ? null
            : codes.Check(ResetKind.Mail, user.Id, code, user.SecurityStamp)
                ?? codes.Check(ResetKind.Handed, user.Id, code, user.SecurityStamp);
        if (user is null || pending is null)
        {
            logger.LogSecurityWarning("Password reset by e-mail refused for {User}: wrong or expired code", userName);
            return AccessResult<UserInfo>.Invalid("code", "This code is wrong or has expired. Ask for a new code.");
        }

        var input = new UserInput(
            user.UserName,
            user.DisplayName,
            password ?? string.Empty,
            user.Kind,
            user.IsServerAdmin,
            Disabled: false,
            Unlock: true
        );
        var result = await accounts.UpdateUserAsync(user.Id, input, null, cancellationToken);
        if (result.Status != AccessStatus.Ok)
            return result;

        codes.Use(pending);
        logger.LogSecurityWarning(
            "Password reset by e-mail: {User} has a new password and is unlocked; its sessions ended",
            user.UserName
        );
        return result;
    }

    /// <summary>
    /// The enabled local account named <paramref name="userName"/>; with <paramref name="mayAsk"/>, only when it may
    /// ask for a code by mail now (mail on, a confirmed address, as ResetFor allows). Completing needs no more than
    /// the account: its code was made only for an account that could have it.
    /// </summary>
    private async Task<UserAccount?> FindAsync(string? userName, bool mayAsk, CancellationToken cancellationToken)
    {
        var name = userName?.Trim();
        if (string.IsNullOrEmpty(name) || (mayAsk && !IsOn))
            return null;
        var resetFor = mayAsk ? sending.Options.ResetFor : MailResetFor.Everyone;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Users.AsNoTracking()
            .FirstOrDefaultAsync(
                u =>
                    u.UserName == name
                    && u.Source == UserAccount.LocalSource
                    && !u.Disabled
                    && (!mayAsk || (u.Email != null && u.EmailConfirmed != null))
                    && (resetFor == MailResetFor.Everyone || !u.IsServerAdmin),
                cancellationToken
            );
    }

    private async Task<UserAccount?> AccountAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Users.AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.Id == userId && u.Source == UserAccount.LocalSource && !u.Disabled,
                cancellationToken
            );
    }
}
