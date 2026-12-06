using System.Text.Json;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// Reads and checks a provider's discovery document (OpenID Connect Discovery 1.0 §3): the issuer it names is the one
/// configured (a final <c>/</c> aside: §4.3 wants them identical, people type them either way), its endpoints are
/// https, it answers with codes, and it can check PKCE S256 when it lists methods at all.
/// </summary>
internal static class DiscoveryDocument
{
    /// <exception cref="SingleSignOnException">What the document lacks.</exception>
    public static OidcProvider Read(JsonElement root, string configuredIssuer)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw Unusable("The provider's discovery document is not a JSON object.");
        var issuer = OidcClient.Text(root, "issuer");
        if (issuer is null || !string.Equals(issuer.TrimEnd('/'), configuredIssuer, StringComparison.Ordinal))
        {
            throw Unusable(
                $"The provider's discovery document names another issuer ({OidcClient.Printable(issuer ?? "none")}): "
                    + "type the issuer exactly as the provider gives it."
            );
        }
        if (!Lists(root, "response_types_supported", "code", absentMeans: false))
            throw Unusable("The provider doesn't answer with codes (response_types_supported has no \"code\").");
        if (!Lists(root, "code_challenge_methods_supported", "S256", absentMeans: true))
            throw Unusable("The provider doesn't take PKCE with S256 (code_challenge_methods_supported).");

        var methods = Words(root, "token_endpoint_auth_methods_supported");
        return new OidcProvider(
            issuer,
            Endpoint(root, "authorization_endpoint")!,
            Endpoint(root, "token_endpoint")!,
            Endpoint(root, "jwks_uri")!,
            Endpoint(root, "userinfo_endpoint", required: false),
            methods.Contains("client_secret_post") && !methods.Contains("client_secret_basic")
        );
    }

    private static Uri? Endpoint(JsonElement root, string name, bool required = true)
    {
        var text = OidcClient.Text(root, name);
        if (text is null && !required)
            return null;
        return
            SingleSignOnOptions.IsHttpsAddress(text?.Split('?')[0])
            && Uri.TryCreate(text, UriKind.Absolute, out var uri)
            ? uri
            : throw Unusable($"The provider's discovery document has no https {name}.");
    }

    /// <summary>
    /// The list <paramref name="name"/> holds <paramref name="value"/>; <paramref name="absentMeans"/> without it.
    /// </summary>
    private static bool Lists(JsonElement root, string name, string value, bool absentMeans) =>
        root.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? Words(root, name).Contains(value)
            : absentMeans;

    private static HashSet<string> Words(JsonElement root, string name) =>
        root.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!)
                .ToHashSet(StringComparer.Ordinal)
            : [];

    private static SingleSignOnException Unusable(string message) => new(SingleSignOnError.Failed, message);
}
