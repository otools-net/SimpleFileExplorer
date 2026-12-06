using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api.Security.ProxyHeaders;

/// <summary>
/// Opens and ends the sessions of a trusted proxy's persons (agents/docs/features/proxy-sign-in.md): the account
/// through <see cref="SingleSignOnAccounts"/> (linked by name, created when allowed, groups mapped, never a server
/// administrator), a browser session marked as the proxy's (<see cref="SfeSession.ProxyPrefix"/>, no second step).
/// </summary>
public sealed class ProxySignIns(
    SingleSignOnAccounts accounts,
    AccessService access,
    SessionRows rows,
    ProxySessionSlots slots,
    ProxyRefusals refusals,
    ILogger<ProxySignIns> logger
)
{
    /// <summary>
    /// Signs <paramref name="person"/> in for this request and the next ones (the cookie); a refused person goes on
    /// without a session, and their refusal is logged once.
    /// </summary>
    public async Task SignInAsync(HttpContext context, ProxyPerson person, ProxySignInOptions options)
    {
        if (refusals.IsRefused(person))
            return;
        if (await KeptAsync(context, person) is var (kept, rowId))
        {
            await SfeSession.SignInAsync(context, kept, null, false, SessionOrigin.Proxy(person.Key, rowId));
            return;
        }

        var address = context.Connection.RemoteIpAddress?.ToString();
        SessionUser user;
        try
        {
            user = await accounts.SignInAsync(person.ToIdentity(), SignInRules.Of(options), context.RequestAborted);
        }
        catch (SingleSignOnException refused)
        {
            refusals.Refuse(person, address, refused.Message);
            return;
        }
        catch (DbUpdateException)
        {
            // The same person's first visit twice at once: the other request made the link, the next one finds it.
            return;
        }

        await SfeSession.SignInAsync(context, user, null, false, SessionOrigin.Proxy(person.Key, null));
        slots.Keep(context, person, user.Id, context.User.SessionId()!);
        context.Response.Cookies.Delete(SfeSession.GuestTenantCookieName(context.Request));
        logger.LogSecurityWarning("Proxy sign-in: {User} signed in from {Address}", user.UserName, address);
    }

    /// <summary>
    /// Ends the request's session, opened by the proxy for someone it no longer names: another person signed in to
    /// the proxy in this browser.
    /// </summary>
    public async Task EndAsync(HttpContext context, ProxyPerson person)
    {
        logger.LogSecurityWarning(
            "Proxy sign-in: the session of {User} ended, the proxy now names {Name} ({Address})",
            context.User.Identity?.Name,
            person.Name,
            context.Connection.RemoteIpAddress?.ToString()
        );
        await SfeSession.SignOutAsync(context);
    }

    /// <summary>
    /// The account and session <paramref name="person"/> got lately from this address and browser, still live, still
    /// enabled and not a server administrator; null to look the account up.
    /// </summary>
    private async Task<(SessionUser User, string RowId)?> KeptAsync(HttpContext context, ProxyPerson person)
    {
        if (slots.Find(context, person) is not { } slot)
            return null;
        var user = await access.GetSessionUserAsync(slot.UserId, context.RequestAborted);
        if (user is null || user.Disabled || user.IsServerAdmin)
            return null;
        return await rows.IsLiveAsync(slot.RowId, slot.UserId, context.RequestAborted) ? (user, slot.RowId) : null;
    }
}
