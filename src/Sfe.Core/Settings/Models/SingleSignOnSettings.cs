using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>
/// The editable part of <see cref="SingleSignOnOptions"/>: server settings, for its administrators. The client secret
/// is typed apart and kept protected (<see cref="Access.SingleSignOn.ClientSecret"/>); private addresses stay in the
/// configuration.
/// </summary>
public sealed class SingleSignOnSettings
{
    /// <inheritdoc cref="SingleSignOnOptions.Enabled"/>
    public bool Enabled { get; set; }

    /// <inheritdoc cref="SingleSignOnOptions.Name"/>
    public string Name { get; set; } = string.Empty;

    /// <inheritdoc cref="SingleSignOnOptions.Issuer"/>
    public string? Issuer { get; set; }

    /// <inheritdoc cref="SingleSignOnOptions.ClientId"/>
    public string? ClientId { get; set; }

    /// <inheritdoc cref="SingleSignOnOptions.Scopes"/>
    public string Scopes { get; set; } = SingleSignOnOptions.DefaultScopes;

    /// <inheritdoc cref="SingleSignOnOptions.GroupsClaim"/>
    public string? GroupsClaim { get; set; }

    /// <inheritdoc cref="SingleSignOnOptions.CreateAccounts"/>
    public bool CreateAccounts { get; set; }

    /// <inheritdoc cref="SingleSignOnOptions.LinkByEmail"/>
    public bool LinkByEmail { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static SingleSignOnSettings From(SingleSignOnOptions options) =>
        new()
        {
            Enabled = options.Enabled,
            Name = options.Name,
            Issuer = options.Issuer,
            ClientId = options.ClientId,
            Scopes = options.Scopes,
            GroupsClaim = options.GroupsClaim,
            CreateAccounts = options.CreateAccounts,
            LinkByEmail = options.LinkByEmail,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(SingleSignOnOptions options)
    {
        options.Enabled = Enabled;
        options.Name = Name;
        options.Issuer = Issuer;
        options.ClientId = ClientId;
        options.Scopes = Scopes;
        options.GroupsClaim = GroupsClaim;
        options.CreateAccounts = CreateAccounts;
        options.LinkByEmail = LinkByEmail;
    }

    /// <summary>Trimmed; empty texts as null (the name as empty, the scopes as the default ones).</summary>
    public void Normalize()
    {
        Name = Name?.Trim() ?? string.Empty;
        Issuer = Text(Issuer);
        ClientId = Text(ClientId);
        GroupsClaim = Text(GroupsClaim);
        Scopes = string.Join(' ', (Scopes ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (Scopes.Length == 0)
            Scopes = SingleSignOnOptions.DefaultScopes;

        static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// What is wrong with each value, by setting key; nothing when they are fine. Each value alone (as mail's): what is
    /// missing for single sign-on to work is <see cref="SingleSignOnOptions.Problem"/>.
    /// </summary>
    public IEnumerable<(string Key, string Message)> Errors()
    {
        const int max = SingleSignOnOptions.MaxTextLength;
        if (Issuer is not null && !SingleSignOnOptions.IsHttpsAddress(Issuer))
        {
            yield return (
                "singleSignOn.issuer",
                "The provider's issuer address, starting with https:// (https://auth.example.com/application/o/sfe/)."
            );
        }
        if (!IsLine(Name, max))
            yield return ("singleSignOn.name", $"A name of at most {max} characters, on one line.");
        if (!IsWord(ClientId, max))
        {
            yield return (
                "singleSignOn.clientId",
                $"The client id as the provider gives it, at most {max} characters."
            );
        }

        if (!IsLine(Scopes, max) || Scopes.Any(c => c is '"' or '\\'))
            yield return ("singleSignOn.scopes", $"Scopes separated by spaces, at most {max} characters in all.");
        if (!IsWord(GroupsClaim, max))
            yield return ("singleSignOn.groupsClaim", "The name of one claim (groups), with no space.");
    }

    private static bool IsLine(string? text, int maxLength) =>
        text is null || (text.Length <= maxLength && !text.Any(char.IsControl));

    private static bool IsWord(string? text, int maxLength) =>
        text is null || (text.Length <= maxLength && !text.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)));
}
