using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Security.ProxyHeaders;

/// <summary>
/// The security line of sign-in headers sent by someone who isn't a trusted proxy: the first at once, then at most one
/// every <see cref="Every"/> with how many were left out, so a flood of them writes little.
/// </summary>
public sealed class UntrustedHeaderLog(TimeProvider clock, ILogger<ProxyPeer> logger)
{
    /// <summary>The least time between two lines.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    private readonly Lock _lock = new();
    private DateTimeOffset _last = DateTimeOffset.MinValue;
    private int _left;

    /// <summary>Notes a request from <paramref name="address"/> that carried <paramref name="header"/>.</summary>
    public void Note(System.Net.IPAddress? address, string header)
    {
        int left;
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            if (now - _last < Every)
            {
                _left++;
                return;
            }
            (_last, left, _left) = (now, _left, 0);
        }
        logger.LogSecurityWarning(
            "Proxy sign-in: a request from {Address}, which is not a trusted proxy (Sfe:Security:TrustedProxies), "
                + "carried the header {Header}: it was ignored ({Left} more since the last line)",
            address?.ToString(),
            header,
            left
        );
    }
}
