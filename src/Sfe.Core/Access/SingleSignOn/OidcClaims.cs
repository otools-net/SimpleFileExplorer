using System.Text.Json;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// The person in a checked ID token's claims, completed by the user info's when its subject is the same (OpenID
/// Connect Core §5.3.2: otherwise they are not used).
/// </summary>
internal static class OidcClaims
{
    /// <summary>At most this many groups are read from the groups claim.</summary>
    public const int MaxGroups = 500;

    public static OidcIdentity IdentityOf(
        string issuer,
        JsonElement idToken,
        JsonElement? userInfo,
        string? groupsClaim
    )
    {
        var subject = OidcClient.Text(idToken, "sub")!;
        var info =
            userInfo is { ValueKind: JsonValueKind.Object } other && OidcClient.Text(other, "sub") == subject
                ? other
                : (JsonElement?)null;

        string? Claim(string name) =>
            (info is { } i ? OidcClient.Text(i, name) : null) ?? OidcClient.Text(idToken, name);

        var verified =
            info is { } withVerified && Has(withVerified, "email_verified")
                ? IsTrue(withVerified, "email_verified")
                : IsTrue(idToken, "email_verified");
        var groups = string.IsNullOrEmpty(groupsClaim)
            ? []
            : GroupsOf(info is { } g && Has(g, groupsClaim) ? g : idToken, groupsClaim);
        return new OidcIdentity(
            issuer,
            subject,
            Clean(Claim("preferred_username")),
            Clean(Claim("name")),
            Clean(Claim("email")),
            verified,
            groups
        );
    }

    /// <summary>
    /// The groups of <paramref name="claim"/>: an array of names, or names separated by spaces or commas.
    /// </summary>
    private static IReadOnlyList<string> GroupsOf(JsonElement claims, string claim)
    {
        if (!claims.TryGetProperty(claim, out var value))
            return [];
        var names = value.ValueKind switch
        {
            JsonValueKind.Array => value
                .EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!),
            JsonValueKind.String => value.GetString()!.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries),
            _ => [],
        };
        return names
            .Select(name => name.Trim())
            .Where(name => name.Length is > 0 and <= 400)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxGroups)
            .ToList();
    }

    private static bool Has(JsonElement claims, string name) => claims.TryGetProperty(name, out _);

    /// <summary><c>true</c>, or the string <c>"true"</c> some providers send.</summary>
    private static bool IsTrue(JsonElement claims, string name) =>
        claims.TryGetProperty(name, out var value)
        && (
            value.ValueKind == JsonValueKind.True
            || value.ValueKind == JsonValueKind.String
                && string.Equals(value.GetString(), "true", StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>Trimmed, control characters dropped; null when nothing is left.</summary>
    private static string? Clean(string? text)
    {
        var kept = text is null ? string.Empty : new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return kept.Length == 0 ? null : kept;
    }
}
