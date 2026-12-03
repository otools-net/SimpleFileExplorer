using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// The short-lived ticket a right password gives when the account has a second step (audit B3, plan 5.3b): signed and
/// encrypted, it names the account (its stamp: a new password ends it), what the sign-in asked for (remember, the
/// known device) and whether the password was weak. Only with it and a code does <c>POST session/second-step</c>
/// sign the account in. Nothing is stored.
/// </summary>
public sealed class SecondStepTickets(IDataProtectionProvider protection)
{
    /// <summary>How long a ticket works.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly ITimeLimitedDataProtector _protector = protection
        .CreateProtector("Sfe.SecondStepTicket.v1")
        .ToTimeLimitedDataProtector();

    /// <summary>A ticket for <paramref name="user"/>, whose password was right, to send back with its code.</summary>
    public string Issue(SessionUser user, bool remember, string? device, bool passwordWeak) =>
        _protector.Protect(
            string.Join(
                '|',
                user.Id.ToString(CultureInfo.InvariantCulture),
                user.SecurityStamp,
                remember ? "1" : "0",
                device ?? string.Empty,
                passwordWeak ? "1" : "0"
            ),
            Lifetime
        );

    /// <summary>The ticket's content when it is genuine and in time; null otherwise.</summary>
    public SecondStepTicket? Read(string? ticket)
    {
        if (string.IsNullOrEmpty(ticket))
            return null;
        try
        {
            return
                _protector.Unprotect(ticket, out _).Split('|')
                    is [var id, var stamp, var remember, var device, var weak]
                && int.TryParse(id, CultureInfo.InvariantCulture, out var userId)
                ? new SecondStepTicket(userId, stamp, remember == "1", device.Length > 0 ? device : null, weak == "1")
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
