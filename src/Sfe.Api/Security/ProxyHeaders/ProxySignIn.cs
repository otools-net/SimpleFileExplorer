using System.Security.Claims;
using Otools.Net.Sfe.Api.Endpoints.WebDav;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Security.ProxyHeaders;

/// <summary>
/// After authentication, makes the request's browser session follow the person its trusted proxy names
/// (<see cref="ProxyPeer"/>, agents/docs/features/proxy-sign-in.md):
/// <list type="bullet">
/// <item>no session: the person is signed in (when they may be);</item>
/// <item>a session the proxy opened for the same person: nothing to do (a hash compared);</item>
/// <item>a session the proxy opened for someone else: it ends, and the person is signed in;</item>
/// <item>a session opened with a password or by the provider: kept, whoever the proxy names;</item>
/// <item>a session the proxy opened, on a request where it names nobody (off, not from a trusted proxy, no header):
/// the request goes on as a visitor's, the cookie kept for when the proxy names its person again.</item>
/// </list>
/// Access tokens and WebDAV requests are left alone: they never use the session.
/// </summary>
public sealed class ProxySignIn(
    RequestDelegate next,
    SettingLayers layers,
    MigrationCoordinator migration,
    ProxySignIns signIns
)
{
    /// <summary>Brings the session in line with the proxy's person, then hands the request on.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        if (!migration.IsBlocking && !BearerTokens.IsBearer(context.Request) && !DavPaths.IsDav(context.Request.Path))
            await FollowProxyAsync(context);
        await next(context);
    }

    private async Task FollowProxyAsync(HttpContext context)
    {
        var person = ProxyPeer.PersonOf(context);
        var opened = context.User.ProxyKey();
        if (person is null)
        {
            if (opened is not null)
                AsVisitor(context);
            return;
        }
        if (opened == person.Key)
            return;
        if (opened is null && context.User.UserId() is not null)
            return;

        if (opened is not null)
            await signIns.EndAsync(context, person);
        await signIns.SignInAsync(context, person, layers.ServerLevel().ProxySignIn);
    }

    /// <summary>The rest of the request sees a visitor without an account; the cookie stays.</summary>
    private static void AsVisitor(HttpContext context)
    {
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        context.RequestServices.GetRequiredService<CurrentAccess>().Reset();
    }
}
