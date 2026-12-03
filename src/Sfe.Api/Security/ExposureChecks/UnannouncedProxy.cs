using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Security.ExposureChecks;

/// <summary>
/// Notices a reverse proxy that doesn't say it is one (audit 2026-12 B1): a request on a loopback connection without
/// forwarding headers (<see cref="LocalVisitor.ComesUnforwarded"/>), from the app's own page on a host that isn't
/// loopback (<see cref="LocalVisitor.PageOfAnotherHost"/>). Behind it every visitor has the proxy's address: they share
/// one sign-in limit, and the cookie isn't Secure. Told once per start as a security warning naming the host and the
/// lines the proxy lacks; kept in memory for the exposure check. Nothing is kept per visitor, and once seen a request
/// costs one read.
/// </summary>
public sealed class UnannouncedProxy(TimeProvider time, ILogger<UnannouncedProxy> logger)
{
    private ProxySighting? _seen;

    /// <summary>The first request that came through such a proxy since the start, or null.</summary>
    public ProxySighting? Seen => Volatile.Read(ref _seen);

    /// <summary>Looks at a request (before any answer): the first one through a silent proxy is logged.</summary>
    public void Note(HttpContext context)
    {
        if (Seen is not null || !LocalVisitor.ComesUnforwarded(context))
            return;
        if (LocalVisitor.PageOfAnotherHost(context.Request.Headers) is not { } page)
            return;

        var sighting = new ProxySighting(page, time.GetUtcNow());
        if (Interlocked.CompareExchange(ref _seen, sighting, null) is not null)
            return;

        logger.LogSecurityWarning(
            "Visitors of {Page} reach SFE through a reverse proxy on this computer that doesn't say whom it serves: "
                + "SFE sees them all as this computer's address (one sign-in limit for everyone, no Secure cookie). "
                + "Add to the proxy: nginx: proxy_set_header Host $host; proxy_set_header X-Forwarded-For "
                + "$proxy_add_x_forwarded_for; proxy_set_header X-Forwarded-Proto $scheme; Apache: "
                + "ProxyPreserveHost On and RequestHeader set X-Forwarded-Proto \"https\". Caddy and Traefik send "
                + "them by themselves. (Told once per start.)",
            page
        );
    }
}
