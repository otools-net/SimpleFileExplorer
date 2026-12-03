namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>A session as its account and administrators see it.</summary>
/// <param name="Id">The session's id, to end it.</param>
/// <param name="Created">When it signed in.</param>
/// <param name="LastUsed">Its last request seen (written at most every few minutes).</param>
/// <param name="Address">The address it signed in from.</param>
/// <param name="Browser">The browser and system in a few words.</param>
/// <param name="Current">The session of the browser asking.</param>
public sealed record SessionView(
    string Id,
    DateTime Created,
    DateTime LastUsed,
    string? Address,
    string? Browser,
    bool Current
);
