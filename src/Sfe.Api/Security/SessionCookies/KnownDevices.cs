using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api.Security.SessionCookies;

/// <summary>
/// The "known device" cookie (audit B4, plan decision D4): after a sign-in, a long-lived signed cookie names the
/// account and a random device id. A sign-in carrying it, for that account, is counted apart: the account's lock and
/// the blocks other addresses earned don't refuse it, and its own wrong passwords are counted per device, so the owner
/// keeps getting in while strangers are locked out. It holds the account's security stamp: a new password or "sign out
/// everywhere" ends it. Nothing is stored on the server.
/// </summary>
public sealed class KnownDevices(IDataProtectionProvider protection, TimeProvider clock)
{
    /// <summary>The cookie that remembers the device.</summary>
    public const string CookieName = "sfe.device";

    /// <summary>How long a device stays known without signing in again (each sign-in renews it).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(365);

    private readonly IDataProtector _protector = protection.CreateProtector("Sfe.KnownDevice.v1");

    /// <summary>
    /// What a known device's tries are counted under in <see cref="SignInThrottle"/>, instead of its address: never an
    /// address's key (<see cref="AddressKeys"/> gives none with this prefix).
    /// </summary>
    public static string ThrottleKey(string device) => "device:" + device;

    /// <summary>
    /// The device id the request's cookie gives for the account named <paramref name="userName"/>, when it was issued
    /// to that account and its stamp is still the account's; null otherwise (no cookie, another account's, a stamp
    /// renewed since, too old, tampered).
    /// </summary>
    public async Task<string?> DeviceOfAsync(
        HttpRequest request,
        string? userName,
        AccessService accounts,
        CancellationToken cancellationToken
    )
    {
        if (Read(request) is not ({ } id, { } stamp, { } device, { } issued))
            return null;
        if (clock.GetUtcNow() - issued >= Lifetime)
            return null;
        var user = await accounts.GetSessionUserAsync(id, cancellationToken);
        return
            user is { Disabled: false }
            && user.SecurityStamp == stamp
            && string.Equals(user.UserName, userName?.Trim(), StringComparison.OrdinalIgnoreCase)
            ? device
            : null;
    }

    /// <summary>The cookie's account id, stamp, device id and date; nulls when it is missing or not ours.</summary>
    private (int? Id, string? Stamp, string? Device, DateTimeOffset? Issued) Read(HttpRequest request)
    {
        if (request.Cookies[CookieName] is not { Length: > 0 } cookie)
            return default;
        try
        {
            return
                _protector.Unprotect(cookie).Split('|') is [var id, var stamp, var device, var issued]
                && int.TryParse(id, CultureInfo.InvariantCulture, out var userId)
                && long.TryParse(issued, CultureInfo.InvariantCulture, out var ticks)
                ? (userId, stamp, device, new DateTimeOffset(ticks, TimeSpan.Zero))
                : default;
        }
        catch (CryptographicException)
        {
            return default;
        }
    }

    /// <summary>Gives (or renews) the browser its cookie for <paramref name="user"/>, keeping its device id.</summary>
    public void Issue(HttpContext context, SessionUser user, string? device)
    {
        device ??= Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        var now = clock.GetUtcNow();
        var value = string.Join(
            '|',
            user.Id.ToString(CultureInfo.InvariantCulture),
            user.SecurityStamp,
            device,
            now.UtcTicks.ToString(CultureInfo.InvariantCulture)
        );
        context.Response.Cookies.Append(
            CookieName,
            _protector.Protect(value),
            new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Strict,
                Secure = context.Request.IsHttps,
                Path = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/",
                Expires = now + Lifetime,
            }
        );
    }
}
