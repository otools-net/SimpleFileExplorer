using System.Security.Cryptography;
using Otools.Net.Sfe.Api.Security.SessionCookies;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// The cookie <c>sfe.passkey</c> that ties a passkey sign-in's challenge to the browser that asked for it: random,
/// HttpOnly, SameSite Strict, under <c>/api</c>, for as long as a challenge. A challenge taken to another browser
/// signs nobody in there.
/// </summary>
public static class PasskeyBrowsers
{
    /// <summary>The cookie's name (the port is added: <see cref="InstanceCookies"/>).</summary>
    public const string CookieName = "sfe.passkey";

    /// <summary>
    /// The browser's value, given now when it has none, and kept for as long as a new challenge (two tabs signing in
    /// share it).
    /// </summary>
    public static string Ensure(HttpContext context)
    {
        var value = Read(context) ?? Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        context.Response.Cookies.Append(
            InstanceCookies.Name(context.Request, CookieName),
            value,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = context.Request.IsHttps,
                IsEssential = true,
                Path = context.Request.PathBase + ApiRoutes.LegacyBase,
                MaxAge = PendingPasskeys.Lifetime,
            }
        );
        return value;
    }

    /// <summary>The browser's value; null without one.</summary>
    public static string? Read(HttpContext context) =>
        context.Request.Cookies[InstanceCookies.Name(context.Request, CookieName)] is { Length: 64 } value
            ? value
            : null;
}
