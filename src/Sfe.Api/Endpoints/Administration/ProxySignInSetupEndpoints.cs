using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.ProxyHeaders;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>
/// Proxy sign-in on this server, for its administrators (Administration › System › Proxy sign-in): where it stands,
/// and what the administrator's own request showed, to set the proxy up. The settings are ordinary server settings
/// (<c>proxySignIn.*</c>), saved through <c>PATCH api/settings</c> (agents/docs/features/proxy-sign-in.md).
/// </summary>
public static class ProxySignInSetupEndpoints
{
    /// <summary>Maps the proxy sign-in route (<c>/proxy-sign-in</c>).</summary>
    public static RouteGroupBuilder MapProxySignInSetupEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/proxy-sign-in", Status)
            .WithTags("Proxy sign-in")
            .RequireRight(Rights.ServerSettings)
            .WithName("GetProxySignInStatus")
            .WithSummary(
                "Whether a trusted proxy's header signs people in, what is missing, the proxies trusted, and what "
                    + "this request showed: the address it came from, and the person its headers named."
            );
        return api;
    }

    private static Ok<ProxySignInStatusView> Status(
        HttpContext context,
        SettingLayers layers,
        IConfiguration configuration,
        TrustedPeers peers,
        IOptions<SecurityOptions> security
    )
    {
        var options = layers.ServerLevel().ProxySignIn;
        var peer = ProxyPeer.PeerOf(context);
        var trusted = peers.Contains(peer);
        var person = trusted ? ProxyPerson.Read(context.Request.Headers, options) : null;
        var problem = ProblemOf(options, configuration, peers);
        return TypedResults.Ok(
            new ProxySignInStatusView(
                problem is null,
                problem,
                security.Value.TrustedProxies.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList(),
                peers.Broad(),
                peer?.ToString(),
                trusted,
                person is null
                    ? null
                    : new ProxyPersonView(person.Name, person.Email, person.DisplayName, person.Groups)
            )
        );
    }

    /// <summary>Why nobody can sign in by the proxy's header; null when they can.</summary>
    internal static string? ProblemOf(ProxySignInOptions options, IConfiguration configuration, TrustedPeers peers)
    {
        if (!options.Enabled)
            return "Proxy sign-in is off.";
        if (ServerModes.IsLocal(configuration))
            return "SFE is in Local mode: only this computer's administrators sign in, with their password.";
        return peers.IsEmpty
            ? "No proxy is named in Sfe:Security:TrustedProxies, so SFE believes the header from no one."
            : null;
    }
}
