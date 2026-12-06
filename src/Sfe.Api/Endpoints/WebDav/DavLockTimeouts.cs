using System.Globalization;
using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// How long a lock lasts (RFC 4918, §10.7): the first value of the <c>Timeout</c> header SFE reads
/// (<c>Second-n</c> or <c>Infinite</c>), at most <c>WebDav:LockMinutes</c>; that longest time when none is sent, or
/// <c>Infinite</c>.
/// </summary>
internal static class DavLockTimeouts
{
    private const int MaxHeader = 256;

    /// <summary>The time the request's lock lasts.</summary>
    public static TimeSpan Of(DavRequest request)
    {
        var minutes = Math.Clamp(request.Space.Options.WebDav.LockMinutes, 1, WebDavOptions.MaxLockMinutes);
        return Of(request.Context.Request.Headers["Timeout"].ToString(), TimeSpan.FromMinutes(minutes));
    }

    /// <summary>The time <paramref name="header"/> asks for, at most <paramref name="longest"/>.</summary>
    public static TimeSpan Of(string header, TimeSpan longest)
    {
        if (header.Length > MaxHeader)
            return longest;
        foreach (var value in header.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (value.Equals("Infinite", StringComparison.OrdinalIgnoreCase))
                return longest;
            if (
                value.StartsWith("Second-", StringComparison.OrdinalIgnoreCase)
                && long.TryParse(value[7..], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            )
            {
                return TimeSpan.FromSeconds(Math.Clamp(seconds, 1, (long)longest.TotalSeconds));
            }
        }
        return longest;
    }
}
