namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>
/// Where single sign-on stands (the settings themselves are <c>singleSignOn.*</c> of <c>api/settings</c>).
/// </summary>
/// <param name="On">The sign-in page offers the provider's button now.</param>
/// <param name="Problem">Why nobody can sign in with the provider, in a sentence; null when they can.</param>
/// <param name="Secret">
/// Where the client secret comes from: `none` (a public client), `page` (typed on the administration page, kept
/// protected) or `configuration` (`Sfe:SingleSignOn:ClientSecret`, which wins). Never the secret itself.
/// </param>
/// <param name="RedirectUri">The address to register at the provider; null without the server's public address.</param>
/// <param name="PrivateAddresses">The provider may be on this computer or its network (the configuration's
/// `Sfe:SingleSignOn:AllowPrivateAddresses`).</param>
public sealed record SingleSignOnStatusView(
    bool On,
    string? Problem,
    string Secret,
    string? RedirectUri,
    bool PrivateAddresses
)
{
    /// <summary>No secret set.</summary>
    public const string NoSecret = "none";

    /// <summary>The secret was typed on the page.</summary>
    public const string SecretOnPage = "page";

    /// <summary>The secret is in the server's configuration.</summary>
    public const string SecretInConfiguration = "configuration";
}

/// <param name="Secret">The client secret, as the provider gives it.</param>
public sealed record ClientSecretInput(string? Secret);

/// <summary>What the test of the provider found, with the settings saved.</summary>
/// <param name="Ok">Every check passed: people can be sent to the provider.</param>
/// <param name="Error">The check that failed, in a sentence; null when all passed.</param>
/// <param name="Passed">The checks that passed, in order, a sentence each.</param>
public sealed record SingleSignOnTestView(bool Ok, string? Error, IReadOnlyList<string> Passed);
