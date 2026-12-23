using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api.Security.SessionCookies;

/// <summary>
/// The sign-in cookie. It holds the account's local id, its security stamp and the library in use, nothing a
/// directory (LDAP...) decides: a directory account's session works like a local one, and changing the stamp (new
/// password, disabled account) ends every session at the next request.
/// </summary>
public static class SfeSession
{
    /// <summary>The cookie's name; the port is added to it (<see cref="InstanceCookies"/>).</summary>
    public const string CookieName = "sfe.session";

    /// <summary>
    /// The library chosen by a visitor without an account (its slug); not a secret, rights are checked anyway. Read and
    /// written as <see cref="GuestTenantCookieName"/>.
    /// </summary>
    public const string GuestTenantCookie = "sfe.guest";

    /// <summary>The guest's library cookie of this instance (its port added: <see cref="InstanceCookies"/>).</summary>
    public static string GuestTenantCookieName(HttpRequest request) => InstanceCookies.Name(request, GuestTenantCookie);

    /// <summary>The claim of the account's security stamp.</summary>
    public const string StampClaim = "sfe:stamp";

    /// <summary>The session's row (<see cref="SessionRows"/>): a cookie whose row is gone is refused.</summary>
    public const string SessionClaim = "sfe:session";

    /// <summary>The claim of the session's library.</summary>
    public const string TenantClaim = "sfe:tenant";

    /// <summary>
    /// How the session was opened, when not with a password: <see cref="SingleSignOn"/> for the provider's sign-in
    /// (agents/docs/features/single-sign-on.md), whose own second step replaces SFE's (<c>SecondStepGuard</c>).
    /// </summary>
    public const string ViaClaim = "sfe:via";

    /// <summary>The <see cref="ViaClaim"/> of a session opened by single sign-on.</summary>
    public const string SingleSignOn = "sso";

    /// <summary>
    /// The start of the <see cref="ViaClaim"/> of a session opened by a trusted proxy's header, followed by the
    /// person's key (agents/docs/features/proxy-sign-in.md): the session counts only while the proxy names them.
    /// </summary>
    public const string ProxyPrefix = "proxy:";

    /// <summary>The session was opened by single sign-on (<see cref="ViaClaim"/>).</summary>
    public static bool IsSingleSignOn(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(ViaClaim) == SingleSignOn;

    /// <summary>The key of the person whose proxy opened the session; null for a session opened otherwise.</summary>
    public static string? ProxyKey(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(ViaClaim) is { } via && via.StartsWith(ProxyPrefix, StringComparison.Ordinal)
            ? via[ProxyPrefix.Length..]
            : null;

    /// <summary>The signed-in account's id; null for a visitor.</summary>
    public static int? UserId(this ClaimsPrincipal principal) =>
        principal.Identity?.IsAuthenticated == true
        && int.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var id
        )
            ? id
            : null;

    /// <summary>The session's library; null when it names none.</summary>
    public static int? TenantId(this ClaimsPrincipal principal) =>
        int.TryParse(principal.FindFirstValue(TenantClaim), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    /// <summary>The session's row id the cookie holds; null for a cookie made before the rows.</summary>
    public static string? SessionId(this ClaimsPrincipal principal) => principal.FindFirstValue(SessionClaim);

    /// <summary>Writes the cookie, and makes the rest of the request see the new session.</summary>
    /// <param name="context">The request.</param>
    /// <param name="user">The account signing in.</param>
    /// <param name="tenantId">The library it works in; null for its first.</param>
    /// <param name="persistent">Keep the session after the browser closes.</param>
    /// <param name="origin">
    /// The session's row when it goes on (a renewal; a new one is made otherwise), and how it was opened.
    /// </param>
    public static async Task SignInAsync(
        HttpContext context,
        SessionUser user,
        int? tenantId,
        bool persistent,
        SessionOrigin? origin = null
    )
    {
        var sessionId = origin?.RowId
            ?? await context.RequestServices.GetRequiredService<SessionRows>().StartAsync(context, user.Id);
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.UserName),
            new(StampClaim, user.SecurityStamp),
            new(SessionClaim, sessionId),
        ];
        if (tenantId is { } tenant)
            claims.Add(new Claim(TenantClaim, tenant.ToString(CultureInfo.InvariantCulture)));
        if (origin?.Via is { } via)
            claims.Add(new Claim(ViaClaim, via));

        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)
        );
        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = persistent }
        );
        context.User = principal;
        context.RequestServices.GetRequiredService<CurrentAccess>().Reset();
    }

    /// <summary>Removes the cookie, and makes the rest of the request see a visitor without an account.</summary>
    public static async Task SignOutAsync(HttpContext context)
    {
        // The archives' passwords given in this session go with it.
        context.RequestServices.GetService<ArchiveUnlocks>()?.Forget(ArchiveUnlocks.OwnerOf(context));
        if (context.User.UserId() is { } userId && context.User.SessionId() is { } sessionId)
        {
            await context
                .RequestServices.GetRequiredService<SessionRows>()
                .EndAsync(userId, sessionId, context.RequestAborted);
        }
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        context.RequestServices.GetRequiredService<CurrentAccess>().Reset();
    }

    /// <summary>
    /// Signs the same account in again with another library or stamp, keeping whether the cookie outlives the browser.
    /// </summary>
    public static async Task RenewAsync(HttpContext context, SessionUser user, int? tenantId)
    {
        var current = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var same = current.Principal?.UserId() == user.Id;
        await SignInAsync(
            context,
            user,
            tenantId,
            current.Properties?.IsPersistent ?? false,
            same ? new SessionOrigin(current.Principal!.SessionId(), current.Principal!.FindFirstValue(ViaClaim)) : null
        );
    }

    /// <summary>
    /// The session's row: refused when it is gone (ended from another device, signed out everywhere, swept); a cookie
    /// made before the rows adopts one now (its cookie is written again with it).
    /// </summary>
    private static async Task<bool> CheckRowAsync(
        CookieValidatePrincipalContext context,
        ClaimsPrincipal principal,
        int userId
    )
    {
        var http = context.HttpContext;
        var rows = http.RequestServices.GetRequiredService<SessionRows>();
        if (principal.SessionId() is { } id)
        {
            if (await rows.IsLiveAsync(id, userId, http.RequestAborted))
                return true;
            context.RejectPrincipal();
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return false;
        }

        var adopted = await rows.StartAsync(http, userId);
        var identity = new ClaimsIdentity(principal.Claims, CookieAuthenticationDefaults.AuthenticationScheme);
        identity.AddClaim(new Claim(SessionClaim, adopted));
        context.ReplacePrincipal(new ClaimsPrincipal(identity));
        context.ShouldRenew = true;
        return true;
    }

    /// <summary>Ends the session of an account disabled since, or whose password or status changed.</summary>
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal?.UserId() is not { } userId)
            return;
        // An install waiting for its update may lack what the accounts' query reads: the session is checked once it is
        // done (nothing but the update page answers meanwhile, and it needs no session).
        if (context.HttpContext.RequestServices.GetRequiredService<Maintenance.MigrationCoordinator>().IsBlocking)
            return;

        var accounts = context.HttpContext.RequestServices.GetRequiredService<AccessService>();
        var user = await accounts.GetSessionUserAsync(userId, context.HttpContext.RequestAborted);
        if (
            user is null
            || user.Disabled
            || user.SecurityStamp != principal.FindFirstValue(StampClaim)
            // A Local server lets only administrators in (ServerModes): another account's session ends.
            || ServerModes.IsLocal(context.HttpContext.RequestServices.GetRequiredService<IConfiguration>())
                && !await accounts.IsAdministratorAsync(userId, context.HttpContext.RequestAborted)
        )
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }
        if (!await CheckRowAsync(context, principal, userId))
            return;
        InstanceCookieManager.RenameShared(context);
    }
}
