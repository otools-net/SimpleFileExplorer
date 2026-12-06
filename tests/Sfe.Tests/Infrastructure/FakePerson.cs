namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>A person of the fake provider.</summary>
public sealed record FakePerson(
    string Subject,
    string? Email = null,
    bool EmailVerified = false,
    string? UserName = null,
    string? Name = null,
    string[]? Groups = null
);
