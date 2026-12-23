using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api.Security.ProxyHeaders;

/// <summary>The person a trusted proxy names in its headers (agents/docs/features/proxy-sign-in.md).</summary>
/// <param name="Name">The user name, as the proxy sends it.</param>
/// <param name="Email">The address, when the proxy sends a valid one.</param>
/// <param name="DisplayName">The full name, when the proxy sends one.</param>
/// <param name="Groups">The groups, when the groups header is set; empty otherwise.</param>
public sealed record ProxyPerson(string Name, string? Email, string? DisplayName, IReadOnlyList<string> Groups)
{
    /// <summary>The most groups read from the groups header.</summary>
    public const int MaxGroups = 200;

    /// <summary>The longest name taken: an account's name, with room left as other ways in leave it.</summary>
    public const int MaxNameLength = AccessDbContext.MaxUserNameLength - 3;

    /// <summary>The link's key (<see cref="SingleSignOnAccounts.KeyOf"/>): the name in lower case.</summary>
    public string Key { get; } = SingleSignOnAccounts.KeyOf(ExternalLogin.ProxySource, Name.ToLowerInvariant());

    /// <summary>The person as <see cref="SingleSignOnAccounts"/> takes them; the proxy's address is believed.</summary>
    public OidcIdentity ToIdentity() =>
        new(ExternalLogin.ProxySource, Name.ToLowerInvariant(), Name, DisplayName, Email, true, Groups);

    /// <summary>The person the headers of <paramref name="options"/> name; null without a usable user name.</summary>
    public static ProxyPerson? Read(IHeaderDictionary headers, ProxySignInOptions options)
    {
        if (Single(headers, options.UserHeader) is not { Length: <= MaxNameLength } name)
            return null;
        var email = Single(headers, options.EmailHeader);
        var shown = Single(headers, options.NameHeader);
        return new ProxyPerson(
            name,
            email is not null && MailAddresses.IsAddress(email) ? email : null,
            shown is { Length: <= 200 } ? shown : null,
            GroupsOf(Single(headers, options.GroupsHeader))
        );
    }

    /// <summary>
    /// The header's one value, trimmed; null when absent, empty, repeated or holding a control character.
    /// </summary>
    private static string? Single(IHeaderDictionary headers, string? header)
    {
        if (string.IsNullOrWhiteSpace(header) || !headers.TryGetValue(header, out var values) || values.Count != 1)
            return null;
        var value = values[0]?.Trim();
        return string.IsNullOrEmpty(value) || value.Any(char.IsControl) ? null : value;
    }

    /// <summary>Groups separated by commas (Authelia) or <c>|</c> (Authentik), trimmed, each once.</summary>
    private static IReadOnlyList<string> GroupsOf(string? value) =>
        value is null
            ? []
            : value
                .Split([',', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxGroups)
                .ToList();
}
