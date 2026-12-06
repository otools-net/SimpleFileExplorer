namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>The person a provider signed in, from its ID token (and user info), checked.</summary>
/// <param name="Issuer">The provider's issuer.</param>
/// <param name="Subject">The provider's id of the person (<c>sub</c>), never reused for another.</param>
/// <param name="UserName">The name the person goes by (<c>preferred_username</c>); null when none.</param>
/// <param name="DisplayName">The person's full name (<c>name</c>); null when none.</param>
/// <param name="Email">The person's address (<c>email</c>); null when none.</param>
/// <param name="EmailVerified">The provider says the address is the person's (<c>email_verified</c>).</param>
/// <param name="Groups">The groups of the configured groups claim; empty without one.</param>
public sealed record OidcIdentity(
    string Issuer,
    string Subject,
    string? UserName,
    string? DisplayName,
    string? Email,
    bool EmailVerified,
    IReadOnlyList<string> Groups
);
