using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Security.ProxyHeaders;

/// <summary>
/// Reads, before <c>UseForwardedHeaders</c> replaces the connection's address by the visitor's, the person a trusted
/// proxy names (agents/docs/features/proxy-sign-in.md): only the connection's own address counts, so an
/// <c>X-Forwarded-For</c> naming a trusted proxy changes nothing. A request from anywhere else loses the sign-in
/// headers (logged now and then). Nothing happens while proxy sign-in is off, or on a Local server, but for the
/// connection's address kept for the status route (<see cref="StatusPath"/>).
/// </summary>
public sealed class ProxyPeer(
    RequestDelegate next,
    SettingLayers layers,
    IConfiguration configuration,
    TrustedPeers peers,
    UntrustedHeaderLog log
)
{
    /// <summary>The route telling an administrator what their own request showed (System › Proxy sign-in).</summary>
    public static readonly PathString StatusPath = ApiRoutes.Base + "/proxy-sign-in";

    private static readonly object PersonKey = new();
    private static readonly object PeerKey = new();

    /// <summary>Notes the person the request's trusted proxy names, or strips the headers, then hands it on.</summary>
    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments(StatusPath))
            context.Items[PeerKey] = context.Connection.RemoteIpAddress;
        var options = layers.ServerLevel().ProxySignIn;
        if (options.Enabled && !ServerModes.IsLocal(configuration))
            Note(context, options);
        return next(context);
    }

    /// <summary>
    /// The person the request's trusted proxy named; null when proxy sign-in is off, the request came from elsewhere,
    /// or it named nobody.
    /// </summary>
    public static ProxyPerson? PersonOf(HttpContext context) => context.Items[PersonKey] as ProxyPerson;

    /// <summary>The connection's own address, on the status route only; null elsewhere.</summary>
    public static System.Net.IPAddress? PeerOf(HttpContext context) => context.Items[PeerKey] as System.Net.IPAddress;

    private void Note(HttpContext context, ProxySignInOptions options)
    {
        if (peers.Contains(context.Connection.RemoteIpAddress))
        {
            context.Items[PersonKey] = ProxyPerson.Read(context.Request.Headers, options);
            return;
        }

        var sent = options.Headers().Where(context.Request.Headers.ContainsKey).ToList();
        if (sent.Count == 0)
            return;
        foreach (var header in sent)
            context.Request.Headers.Remove(header);
        log.Note(context.Connection.RemoteIpAddress, sent[0]);
    }
}
