using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Otools.Net.Sfe.Api.Security.ProtectedSecrets;

/// <summary>
/// The pass a guest gets by opening a public share with its token (and password): a cookie <c>sfe.share.&lt;id&gt;</c>
/// holding the share's id and <c>PassStamp</c> under the server's Data Protection keys (a purpose of its own), for
/// <see cref="Lifetime"/>. It is sent only to that share's routes (its path), never from another site's page
/// (<c>SameSite=Strict</c>), never to scripts (HttpOnly). A new password, a new address or the end of the share
/// changes the stamp: every pass given before stops (agents/docs/features/public-shares.md, §4).
/// </summary>
public sealed class SharePasses(IDataProtectionProvider provider)
{
    /// <summary>How long a pass works; the guest page then opens the share again from its link.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    private readonly ITimeLimitedDataProtector _protector = provider
        .CreateProtector("Sfe.SharePass.v1")
        .ToTimeLimitedDataProtector();

    /// <summary>The cookie holding the pass of share <paramref name="id"/>.</summary>
    public static string CookieName(long id) => "sfe.share." + id.ToString(CultureInfo.InvariantCulture);

    /// <summary>The path of the routes of share <paramref name="id"/>, under the app's own path.</summary>
    public static string CookiePath(HttpRequest request, long id) =>
        $"{request.PathBase}{ApiRoutes.SharedRoutes}/{id.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Gives the request's visitor a pass for share <paramref name="id"/> at stamp <paramref name="stamp"/>.
    /// </summary>
    public void Give(HttpContext context, long id, int stamp)
    {
        var value = _protector.Protect(Payload(id, stamp), Lifetime);
        context.Response.Cookies.Append(
            CookieName(id),
            value,
            new CookieOptions
            {
                Path = CookiePath(context.Request, id),
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = context.Request.IsHttps,
                MaxAge = Lifetime,
                IsEssential = true,
            }
        );
    }

    /// <summary>
    /// The stamp of the request's pass for share <paramref name="id"/>; null without a genuine one for that share
    /// still in its lifetime (another share's pass renamed holds another id).
    /// </summary>
    public int? StampOf(HttpContext context, long id)
    {
        if (context.Request.Cookies[CookieName(id)] is not { Length: > 0 } value)
            return null;
        string payload;
        try
        {
            payload = _protector.Unprotect(value, out _);
        }
        catch (CryptographicException)
        {
            return null;
        }

        var parts = payload.Split(':');
        return
            parts.Length == 2
            && parts[0] == id.ToString(CultureInfo.InvariantCulture)
            && int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var stamp)
            ? stamp
            : null;
    }

    private static string Payload(long id, int stamp) => string.Create(CultureInfo.InvariantCulture, $"{id}:{stamp}");
}
