using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Core.Access.EmailAddresses;

/// <summary>
/// An account's e-mail address as an administrator sets it (<see cref="UserInput.Email"/>): null keeps it (callers
/// that don't know the field never erase it), empty removes it, an address replaces it. Set by an administrator it
/// counts as confirmed at once: they can already set the password (plan D6).
/// </summary>
public static class AccountEmails
{
    /// <summary>Why <paramref name="email"/> can't be saved; null when it can (or is kept or removed).</summary>
    public static string? Error(string? email) =>
        string.IsNullOrWhiteSpace(email) || MailAddresses.IsAddress(email)
            ? null
            : $"One e-mail address (ann@example.com), at most {MailAddresses.MaxLength} characters.";

    /// <summary>
    /// Applies <paramref name="email"/> (checked by <see cref="Error"/>) to <paramref name="user"/>; true when the
    /// address changed. A new address is confirmed at <paramref name="now"/>; the same one keeps its confirmation.
    /// </summary>
    public static bool Apply(UserAccount user, string? email, DateTime now)
    {
        if (email is null)
            return false;
        var address = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        if (string.Equals(address, user.Email, StringComparison.OrdinalIgnoreCase))
            return false;
        user.Email = address;
        user.EmailConfirmed = address is null ? null : now;
        return true;
    }
}
