namespace Otools.Net.Sfe.Api.Security.BearerAccess;

/// <summary>An access token a request presents, for <see cref="TokenCheck"/>.</summary>
/// <param name="Presented">The token as sent.</param>
/// <param name="UserName">The account name sent with it (Basic), which must be the token's; null with a bearer.</param>
/// <param name="Scheme">The authentication scheme the request is signed in by.</param>
public sealed record TokenAttempt(string Presented, string? UserName, string Scheme);
