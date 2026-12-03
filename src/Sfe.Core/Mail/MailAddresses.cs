using MimeKit;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>E-mail addresses as people type them: one bare address, checked by MimeKit's parser.</summary>
public static class MailAddresses
{
    /// <summary>The longest address that can be delivered (RFC 5321's path less its brackets).</summary>
    public const int MaxLength = 254;

    /// <summary>
    /// <paramref name="text"/> is one address, trimmed, nothing else: no name (<c>Ann &lt;ann@example.com&gt;</c>),
    /// no list, no space or control character, at most <see cref="MaxLength"/> characters.
    /// </summary>
    public static bool IsAddress(string? text)
    {
        var address = text?.Trim();
        if (!IsOneWord(address))
            return false;
        return MailboxAddress.TryParse(ParserOptions.Default, address, out var mailbox)
            && string.IsNullOrEmpty(mailbox.Name)
            && mailbox.Address == address
            && address.IndexOf('@') is > 0 and var at
            && at < address.Length - 1;
    }

    /// <summary>Not empty, not too long, no space nor control character (a header could be slipped in).</summary>
    private static bool IsOneWord([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? text) =>
        text is { Length: > 0 and <= MaxLength } && !text.Any(c => char.IsControl(c) || char.IsWhiteSpace(c));
}
