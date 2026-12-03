using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// The end of a sign-in, once everything it needs is checked (the password; the second step when the account has one):
/// the session's cookie, the known device's, and the answer saying whether the password typed was weak.
/// </summary>
internal static class SignInCompletion
{
    public static async Task<SessionInfo> CompleteAsync(
        HttpContext context,
        SessionUser user,
        bool remember,
        string? device,
        bool passwordWeak
    )
    {
        await SfeSession.SignInAsync(context, user, context.User.TenantId(), remember);
        context.Response.Cookies.Delete(SfeSession.GuestTenantCookieName(context.Request));
        context.RequestServices.GetRequiredService<KnownDevices>().Issue(context, user, device);
        return await SessionEndpoints.DescribeAsync(context) with { PasswordWeak = passwordWeak };
    }
}
