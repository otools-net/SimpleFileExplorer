namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A signed-in session (audit B6): its random id is in the sign-in cookie, so one session can be listed and ended, and
/// signing out ends it on the server too. A cookie whose row is gone is refused.
/// </summary>
public sealed class UserSession
{
    /// <summary>32 random hexadecimal digits: a session can't be guessed from another's.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The account signed in.</summary>
    public int UserId { get; set; }

    /// <summary>When it signed in.</summary>
    public DateTime Created { get; set; }

    /// <summary>The last request seen, written at most every few minutes.</summary>
    public DateTime LastUsed { get; set; }

    /// <summary>The address it signed in from (the visitor's, behind a trusted proxy).</summary>
    public string? Address { get; set; }

    /// <summary>The browser and system in a few words ("Firefox on Windows").</summary>
    public string? Browser { get; set; }

    /// <summary>
    /// Signed in from an address none of the account's other sessions came from: told to them at their next load
    /// (plan 5.2c). Null for rows made before (as false).
    /// </summary>
    public bool? FromNewAddress { get; set; }
}
