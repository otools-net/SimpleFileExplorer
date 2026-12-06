using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// Signing in with the OpenID Connect provider (agents/docs/features/single-sign-on.md §3): <c>session/sso/start</c>
/// sends the browser to the provider, <see cref="ApiRoutes.SingleSignOnCallback"/> takes it back, checks everything and
/// opens the session. Both are browser navigations (GET, anonymous, the sign-in rate limit) that end in a redirect:
/// into the app once signed in, else to the sign-in page with a fixed error code (<c>login?sso=</c>).
/// </summary>
public static class SingleSignOnEndpoints
{
    /// <summary>The cookie binding a sign-in to the browser that started it (its state).</summary>
    public const string CookieName = "sfe.sso";

    private static readonly string StartDescription = $"""
        Opened by the sign-in page's button, as a navigation. `return` is a path of the app to open once signed in
        (anything else opens the app's start); `remember` keeps the session after the browser closes. A browser on
        another address than the server's public address is sent there first. The sign-in waits
        {PendingSingleSignOns.Lifetime.TotalMinutes:0} minutes for the person to come back. Errors send the browser
        to `login?sso=<code>`: `failed`, `refused`, `expired`, `no-account`, `disabled`.
        """;

    internal static void Map(RouteGroupBuilder session)
    {
        session
            .MapGet("/sso/start", StartAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("StartSingleSignOn")
            .WithSummary("Sends the browser to the single sign-on provider to sign in.")
            .WithDescription(StartDescription);

        session
            .MapGet("/sso/callback", CallbackAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("SingleSignOnCallback")
            .WithSummary("Where the provider sends the browser back: checks the answer and signs the person in.")
            .WithDescription(
                $"Registered at the provider as `<public address>{ApiRoutes.SingleSignOnCallback}` (unversioned for "
                    + "good). Only the browser that started the sign-in can end it, once."
            );
    }

    private static async Task<RedirectHttpResult> StartAsync(
        [AsParameters] SingleSignOnServices services,
        [AsParameters] SingleSignOnStartQuery query,
        CancellationToken cancellationToken
    )
    {
        var context = services.Context;
        var (options, publicAddress) = services.Settings();
        if (services.Problem() is { } problem)
            return services.Refused(SingleSignOnError.Failed, $"single sign-on can't be used: {problem}");

        var origin = publicAddress!.Trim().TrimEnd('/');
        if (query.Hop == 0 && !SingleSignOnServices.IsOrigin(context.Request, origin))
            return TypedResults.Redirect(origin + "/" + ApiRoutes.LinkBase + "/session/sso/start" + query.Again());

        var redirectUri = origin + ApiRoutes.SingleSignOnCallback;
        OidcStart start;
        try
        {
            start = await services.SignIns.BeginAsync(options, redirectUri, cancellationToken);
        }
        catch (SingleSignOnException error)
        {
            return services.Refused(error.Error, error.Message);
        }

        var pending = new PendingOidcSignIn(
            start.State,
            start.Nonce,
            start.Verifier,
            redirectUri,
            SingleSignOnStartQuery.LocalPath(query.Return),
            query.Remember,
            services.Pending.NewExpiry()
        );
        if (!services.Pending.Add(pending))
            return services.Refused(SingleSignOnError.Failed, "too many sign-ins are waiting for their provider");
        context.Response.Cookies.Append(
            InstanceCookies.Name(context.Request, CookieName),
            start.State,
            CookieOptionsOf(context, PendingSingleSignOns.Lifetime)
        );
        return TypedResults.Redirect(start.AuthorizationUrl.AbsoluteUri);
    }

    private static async Task<RedirectHttpResult> CallbackAsync(
        [AsParameters] SingleSignOnServices services,
        [AsParameters] SingleSignOnAnswer answer,
        CancellationToken cancellationToken
    )
    {
        var context = services.Context;
        var cookieName = InstanceCookies.Name(context.Request, CookieName);
        var cookie = context.Request.Cookies[cookieName];
        context.Response.Cookies.Delete(cookieName, CookieOptionsOf(context, TimeSpan.Zero));
        // Taken whatever comes next: a state is used once.
        var pending = services.Pending.Take(answer.State);
        if (pending is null || cookie is null || !SameText(cookie, answer.State!))
        {
            return services.Refused(
                SingleSignOnError.Expired,
                "the sign-in is unknown, late, used, or was started in another browser"
            );
        }
        if (answer.Error is { } said)
            return services.Refused(SingleSignOnError.Refused, $"the provider answered {answer.Described(said)}");
        if (string.IsNullOrEmpty(answer.Code))
            return services.Refused(SingleSignOnError.Refused, "the provider gave no code");
        if (services.Problem() is { } problem)
            return services.Refused(SingleSignOnError.Failed, $"single sign-on can't be used: {problem}");

        var (options, _) = services.Settings();
        try
        {
            var identity = await services.SignIns.CompleteAsync(options, pending, answer.Code, cancellationToken);
            var user = await services.Accounts.SignInAsync(identity, options, cancellationToken);
            await SfeSession.SignInAsync(context, user, null, pending.Remember, SessionOrigin.SingleSignOn);
            context.Response.Cookies.Delete(SfeSession.GuestTenantCookieName(context.Request));
            services.Logger.LogSecurityWarning(
                "Single sign-on: {User} signed in from {Address}",
                user.UserName,
                context.Connection.RemoteIpAddress?.ToString()
            );
            return TypedResults.Redirect(context.Request.PathBase + pending.ReturnPath);
        }
        catch (SingleSignOnException error)
        {
            return services.Refused(error.Error, error.Message);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException)
        {
            // The same person's first sign-in twice at once: the other one made the link.
            return services.Refused(SingleSignOnError.Failed, "the account was linked by another sign-in meanwhile");
        }
    }

    /// <summary>
    /// The sign-in's cookie: HttpOnly, sent back from the provider's redirect (Lax), under <c>/api</c>.
    /// </summary>
    private static CookieOptions CookieOptionsOf(HttpContext context, TimeSpan lifetime) =>
        new()
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
            IsEssential = true,
            Path = context.Request.PathBase + ApiRoutes.LegacyBase,
            MaxAge = lifetime,
        };

    private static bool SameText(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
