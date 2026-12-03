using System.Collections.Concurrent;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Core.Access.EmailAddresses;

/// <summary>
/// The addresses accounts give for themselves (plan 2.3), each waiting for the code mailed to it: one per account,
/// in memory only (a restart forgets them: ask again), <see cref="Lifetime"/> long, dropped after
/// <see cref="MaxWrongCodes"/> wrong codes. The routes count wrong codes and passwords as wrong sign-ins too.
/// </summary>
public sealed class EmailConfirmations(MailQueue queue, TimeProvider clock)
{
    /// <summary>How long a confirmation code stays valid.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>The least time between two codes for one account.</summary>
    public static readonly TimeSpan Resend = TimeSpan.FromMinutes(1);

    /// <summary>Wrong codes after which the confirmation is dropped.</summary>
    public const int MaxWrongCodes = 5;

    private readonly ConcurrentDictionary<int, PendingEmail> _pending = new();

    /// <summary>The address <paramref name="account"/> is confirming, while its code works; null otherwise.</summary>
    public PendingEmail? PendingOf(int account) =>
        _pending.TryGetValue(account, out var pending) && pending.Expires > clock.GetUtcNow() ? pending : null;

    /// <summary>
    /// Mails a new code to <paramref name="address"/> (checked by the caller) for <paramref name="account"/>,
    /// replacing the address it was confirming.
    /// </summary>
    public EmailBegin Begin(UserInfo account, string address)
    {
        var now = clock.GetUtcNow();
        if (PendingOf(account.Id) is { } last && now - last.Sent < Resend)
            return EmailBegin.TooSoon;

        var pending = new PendingEmail(address.Trim(), GeneratedSetupCode.Generate(), now, now + Lifetime, 0);
        if (!queue.Enqueue(AccountEmailNotices.ConfirmationCode(pending, account)))
            return EmailBegin.NotSent;
        _pending[account.Id] = pending;
        return EmailBegin.Sent;
    }

    /// <summary>
    /// The address <paramref name="code"/> confirms for <paramref name="account"/>, taken out of the waiting ones;
    /// null when the code is wrong (counted) or nothing waits.
    /// </summary>
    public string? Confirm(int account, string? code)
    {
        if (PendingOf(account) is not { } pending)
            return null;
        if (
            PasswordHashing.SameSecret(GeneratedSetupCode.Normalize(code), GeneratedSetupCode.Normalize(pending.Code))
            && _pending.TryRemove(new(account, pending))
        )
        {
            return pending.Address;
        }

        var counted = pending with { WrongCodes = pending.WrongCodes + 1 };
        if (counted.WrongCodes >= MaxWrongCodes)
            _pending.TryRemove(new(account, pending));
        else
            _pending.TryUpdate(account, counted, pending);
        return null;
    }

    /// <summary>Forgets the address <paramref name="account"/> was confirming.</summary>
    public void Cancel(int account) => _pending.TryRemove(account, out _);
}
