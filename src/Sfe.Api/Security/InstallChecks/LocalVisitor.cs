using System.Net;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api.Security.InstallChecks;

/// <summary>
/// Visitors on the server's own computer, for what only they may skip: the setup code of a new install, with the link
/// of its first start (<see cref="SetupCodeWaivedAsync"/>), and the one-time sign-in link of <see cref="FastSignIn"/>.
/// </summary>
public static class LocalVisitor
{
    /// <summary>What a browser sends as <c>Origin</c> from a sandboxed frame (no origin of its own).</summary>
    private const string OpaqueOrigin = "null";

    /// <summary>
    /// The request comes straight from this computer: a loopback connection, not passed on by a proxy (a local proxy
    /// would bring other computers' visitors), for a loopback host name. The host name keeps out pages of other sites
    /// that make their own name point at 127.0.0.1 (DNS rebinding) to reach the server through the visitor's browser.
    /// A proxy that says nothing (nginx's bare <c>proxy_pass</c> rewrites the host to <c>localhost</c> and adds no
    /// header: audit 2026-12 B1) still lets the browser's own headers through: the page's address in <c>Origin</c> or
    /// <c>Referer</c> names the public host, and another site's page is <c>Sec-Fetch-Site: cross-site</c>.
    /// </summary>
    public static bool IsOnThisComputer(HttpContext context) =>
        ComesUnforwarded(context)
        && IsLoopbackName(context.Request.Host.Host)
        && !ComesFromAnotherPage(context.Request.Headers);

    /// <summary>
    /// A loopback connection without any forwarding header: this computer, or a proxy on it that says nothing (a
    /// proxy that does say is resolved by <c>UseForwardedHeaders</c> before, which leaves <c>X-Original-For</c>).
    /// </summary>
    public static bool ComesUnforwarded(HttpContext context)
    {
        var headers = context.Request.Headers;
        return context.Connection.RemoteIpAddress is { } address
            && IPAddress.IsLoopback(address)
            && !headers.ContainsKey("X-Forwarded-For")
            && !headers.ContainsKey("X-Original-For")
            && !headers.ContainsKey("Forwarded");
    }

    /// <summary>
    /// The browser says the request comes from a page of another host: <c>Origin</c> or <c>Referer</c> naming a host
    /// that isn't loopback, or <c>Sec-Fetch-Site: cross-site</c>. A request with none of them (curl, an external
    /// player) passes. <c>Origin: null</c> names no host: the Flash viewer's frame of no origin sends it, cross-site.
    /// </summary>
    public static bool ComesFromAnotherPage(IHeaderDictionary headers)
    {
        var origin = headers.Origin.ToString();
        return NamesAnotherHost(origin)
            || NamesAnotherHost(headers.Referer.ToString())
            || (
                string.Equals(headers["Sec-Fetch-Site"].ToString(), "cross-site", StringComparison.OrdinalIgnoreCase)
                && origin != OpaqueOrigin
            );
    }

    /// <summary>
    /// The address (scheme, host, port) of the app's own page that isn't on a loopback host, as the browser gives it
    /// in <c>Origin</c> or <c>Referer</c> of a same-origin request (another site's page doesn't count: it is not a
    /// proxy); null otherwise.
    /// </summary>
    public static string? PageOfAnotherHost(IHeaderDictionary headers)
    {
        var site = headers["Sec-Fetch-Site"].ToString();
        if (site.Length > 0 && !string.Equals(site, "same-origin", StringComparison.OrdinalIgnoreCase))
            return null;
        foreach (var value in new[] { headers.Origin.ToString(), headers.Referer.ToString() })
        {
            if (
                Uri.TryCreate(value, UriKind.Absolute, out var uri)
                && uri.Scheme is "http" or "https"
                && !IsLoopbackName(uri.Host)
            )
            {
                return uri.GetLeftPart(UriPartial.Authority);
            }
        }

        return null;
    }

    /// <summary>An address whose host isn't loopback; one that can't be read counts as another host.</summary>
    private static bool NamesAnotherHost(string value) =>
        value.Length > 0
        && value != OpaqueOrigin
        && !(Uri.TryCreate(value, UriKind.Absolute, out var uri) && IsLoopbackName(uri.Host));

    /// <summary><c>localhost</c>, a name under it, or a loopback address (IPv6 with or without brackets).</summary>
    private static bool IsLoopbackName(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host.Trim('[', ']'), out var named) && IPAddress.IsLoopback(named));

    /// <summary>
    /// The setup may skip the code for this visitor: a new install (<see cref="SetupService.IsFreshAsync"/>) set up
    /// from this computer in the browser SFE opened, or with the link its console shows (<see cref="LocalSetupLink"/>:
    /// being on this computer is not enough), unless <see cref="SetupOptions.LocalWithoutCode"/> is off or the server's
    /// configuration makes it External (a server for others: whoever runs it gives the code). External chosen on the
    /// setup page by this very visitor keeps the waiver, which the rest of that setup needs.
    /// </summary>
    public static async Task<bool> SetupCodeWaivedAsync(HttpContext context)
    {
        var services = context.RequestServices;
        return services.GetRequiredService<IOptionsMonitor<SetupOptions>>().CurrentValue.LocalWithoutCode
            && IsOnThisComputer(context)
            && services.GetRequiredService<LocalSetupLink>().IsCarriedBy(context.Request)
            && !ExternalByConfiguration(services)
            && await services.GetRequiredService<SetupService>().IsFreshAsync(context.RequestAborted);
    }

    /// <summary>
    /// The mode is External and set by the configuration (appsettings, environment, command line), not the setup page.
    /// </summary>
    public static bool ExternalByConfiguration(IServiceProvider services)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        if (ServerModes.InEffect(configuration) != ServerMode.External)
            return false;
        var installation = services.GetRequiredService<InstallationSettings>();
        // Not in the installation file (which only the setup page writes) = from the configuration.
        return installation.SetByConfiguration(ServerModes.Key) is not null || !installation.FileHolds(ServerModes.Key);
    }
}
