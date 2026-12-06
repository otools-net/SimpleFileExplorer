using Microsoft.IdentityModel.Tokens;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>One thing wrong in the ID token the fake provider gives.</summary>
public sealed record TokenTweaks(
    string? Issuer = null,
    string? Audience = null,
    string? Nonce = null,
    SecurityKey? Key = null,
    bool Unsigned = false,
    TimeSpan Shift = default
);
