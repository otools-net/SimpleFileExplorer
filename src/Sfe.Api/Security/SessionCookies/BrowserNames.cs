namespace Otools.Net.Sfe.Api.Security.SessionCookies;

/// <summary>
/// A browser and system in a few words, from its <c>User-Agent</c>, for the list of sessions ("Firefox on Windows").
/// Only a hint for people: a program may send anything there.
/// </summary>
public static class BrowserNames
{
    /// <summary>The browser and system of <paramref name="userAgent"/>; null when it tells neither.</summary>
    public static string? Describe(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return null;
        var browser = Browser(userAgent);
        var system = System(userAgent);
        return system is null ? browser : $"{browser} on {system}";
    }

    private static string Browser(string agent) =>
        agent switch
        {
            _ when agent.Contains("Edg/", StringComparison.Ordinal) => "Edge",
            _ when agent.Contains("Firefox/", StringComparison.Ordinal) => "Firefox",
            _ when agent.Contains("OPR/", StringComparison.Ordinal) => "Opera",
            _ when agent.Contains("Chrome/", StringComparison.Ordinal) => "Chrome",
            _ when agent.Contains("Safari/", StringComparison.Ordinal) => "Safari",
            _ => agent.Split('/', ' ')[0] is { Length: > 0 and <= 30 } name ? name : "A program",
        };

    private static string? System(string agent) =>
        agent switch
        {
            _ when agent.Contains("Android", StringComparison.Ordinal) => "Android",
            _ when agent.Contains("iPhone", StringComparison.Ordinal) => "iPhone",
            _ when agent.Contains("iPad", StringComparison.Ordinal) => "iPad",
            _ when agent.Contains("Windows", StringComparison.Ordinal) => "Windows",
            _ when agent.Contains("Mac OS X", StringComparison.Ordinal) => "macOS",
            _ when agent.Contains("CrOS", StringComparison.Ordinal) => "ChromeOS",
            _ when agent.Contains("Linux", StringComparison.Ordinal) => "Linux",
            _ => null,
        };
}
