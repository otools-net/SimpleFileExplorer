using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>
/// The editable part of <see cref="ProxySignInOptions"/>: server settings, for its administrators. Which proxies are
/// believed stays in the configuration (<c>Sfe:Security:TrustedProxies</c>).
/// </summary>
public sealed class ProxySignInSettings
{
    /// <inheritdoc cref="ProxySignInOptions.Enabled"/>
    public bool Enabled { get; set; }

    /// <inheritdoc cref="ProxySignInOptions.UserHeader"/>
    public string UserHeader { get; set; } = ProxySignInOptions.DefaultUserHeader;

    /// <inheritdoc cref="ProxySignInOptions.EmailHeader"/>
    public string? EmailHeader { get; set; }

    /// <inheritdoc cref="ProxySignInOptions.NameHeader"/>
    public string? NameHeader { get; set; }

    /// <inheritdoc cref="ProxySignInOptions.GroupsHeader"/>
    public string? GroupsHeader { get; set; }

    /// <inheritdoc cref="ProxySignInOptions.CreateAccounts"/>
    public bool CreateAccounts { get; set; }

    /// <inheritdoc cref="ProxySignInOptions.SignOutAddress"/>
    public string? SignOutAddress { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static ProxySignInSettings From(ProxySignInOptions options) =>
        new()
        {
            Enabled = options.Enabled,
            UserHeader = options.UserHeader,
            EmailHeader = options.EmailHeader,
            NameHeader = options.NameHeader,
            GroupsHeader = options.GroupsHeader,
            CreateAccounts = options.CreateAccounts,
            SignOutAddress = options.SignOutAddress,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(ProxySignInOptions options)
    {
        options.Enabled = Enabled;
        options.UserHeader = UserHeader;
        options.EmailHeader = EmailHeader;
        options.NameHeader = NameHeader;
        options.GroupsHeader = GroupsHeader;
        options.CreateAccounts = CreateAccounts;
        options.SignOutAddress = SignOutAddress;
    }

    /// <summary>Trimmed; empty texts as null (the user header as the default one).</summary>
    public void Normalize()
    {
        UserHeader = Text(UserHeader) ?? ProxySignInOptions.DefaultUserHeader;
        EmailHeader = Text(EmailHeader);
        NameHeader = Text(NameHeader);
        GroupsHeader = Text(GroupsHeader);
        SignOutAddress = Text(SignOutAddress);

        static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>What is wrong with each value, by setting key; nothing when they are fine.</summary>
    public IEnumerable<(string Key, string Message)> Errors()
    {
        const string HeaderMessage = "The name of one header, such as Remote-User, with no space.";
        var headers = new (string Key, string? Value)[]
        {
            ("proxySignIn.userHeader", UserHeader),
            ("proxySignIn.emailHeader", EmailHeader),
            ("proxySignIn.nameHeader", NameHeader),
            ("proxySignIn.groupsHeader", GroupsHeader),
        };
        foreach (var (key, value) in headers)
        {
            if (value is not null && !ProxySignInOptions.IsHeaderName(value))
                yield return (key, HeaderMessage);
        }
        var named = headers.Where(h => h.Value is not null).Select(h => h.Value!).ToList();
        if (named.Distinct(StringComparer.OrdinalIgnoreCase).Count() < named.Count)
            yield return ("proxySignIn.userHeader", "Each header may be used for one thing only.");
        if (SignOutAddress is not null && !ProxySignInOptions.IsWebAddress(SignOutAddress))
        {
            yield return (
                "proxySignIn.signOutAddress",
                "The proxy's sign-out address, starting with https:// (https://auth.example.com/logout)."
            );
        }
    }
}
