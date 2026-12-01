namespace Otools.Net.Sfe.Api.Endpoints;

/// <summary>A session as its account and administrators see it.</summary>
/// <param name="Current">The session of the browser asking.</param>
public sealed record SessionView(
    string Id,
    DateTime Created,
    DateTime LastUsed,
    string? Address,
    string? Browser,
    bool Current
);
