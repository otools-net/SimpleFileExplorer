using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

public static partial class SessionEndpoints
{
    /// <summary>The rate limit of sign-ins.</summary>
    public const string SignInRateLimit = "sign-in";

    /// <summary>The problem type of a sign-in refused because a Local server lets only administrators in.</summary>
    public const string LocalAdministratorsOnlyType = ProblemTypes.LocalAdministratorsOnly;
    private const string LocalAdministratorsOnly =
        "SFE is in Local mode: only its administrators sign in. Ask one to set it to External to let others in.";

    private const string SignInDescription = """
        `remember` keeps the session after the browser closes (for `Sfe:Security:SessionDays` without use). A
        Local server (`Sfe:Mode`) lets only administrators in (server administrators, members of a space's
        Administrators group): others get 400 `local-administrators-only`.
        """;

    private static readonly string FastSignInDescription = $"""
        Only with `Sfe:FastSignIn` (Administration › System › Start-up), from the server's own computer, while
        the server has a single enabled administrator. The link (`token`) is made when SFE starts, works once
        and for {FastSignIn.Lifetime.TotalMinutes:0} minute. Whatever happens, the answer sends the browser to
        the app.
        """;

    private static readonly string RequestAccountRecoveryDescription = $"""
        For a server administrator locked out (wrong passwords from someone else) or who forgot the password.
        The code appears in the server's console and in `recovery-code.txt` beside the setup code file, for
        {AccountRecovery.Lifetime.TotalMinutes:0} minutes; asking again shows the same code. The answer is the
        same whatever the name, so it doesn't tell which accounts exist.
        """;

    /// <summary>Maps the session routes (<c>/session</c>…).</summary>
    public static RouteGroupBuilder MapSessionEndpoints(this RouteGroupBuilder api)
    {
        var session = api.MapGroup("/session").WithTags("Session").SessionOnly();

        MapSignIn(session);

        MapRecovery(session);
        PasswordResetEndpoints.Map(session);
        SingleSignOnEndpoints.Map(session);

        return api;
    }

    /// <summary>Signing in and out, and the space chosen.</summary>
    private static void MapSignIn(RouteGroupBuilder session)
    {
        session
            .MapGet("/", async (HttpContext context, CancellationToken _) =>
                TypedResults.Ok(await DescribeAsync(context))
            )
            .AllowAnonymous()
            .WithName("GetSession")
            .WithSummary("Who is signed in, in which space, and what the sign-in page offers.");

        session
            .MapPost("/login", SignInAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithName("SignIn")
            .WithSummary("Signs in with a name and password.")
            .WithDescription(SignInDescription);

        session
            .MapPost("/logout", SignOutAsync)
            .AllowAnonymous()
            .WithName("SignOut")
            .WithSummary("Signs out.")
            .WithDescription(
                "A session that a trusted proxy opened answers the proxy's sign-out page in `signOutAddress` (when "
                    + "set): the browser goes there next."
            );

        session
            .MapPost("/guest", ChooseGuestTenantAsync)
            .AllowAnonymous()
            .WithName("BrowseAsGuest")
            .WithSummary(
                "Picks the space a visitor without an account browses, among those open to guests (signs out first)."
            );

        session
            .MapPost("/tenant", SwitchTenantAsync)
            .AllowAnonymous()
            .WithName("SwitchTenant")
            .WithSummary("Switches the signed-in account to another of its spaces.");
    }

    /// <summary>The start link, a forgotten password, a changed one.</summary>
    private static void MapRecovery(RouteGroupBuilder session)
    {
        session
            .MapGet("/start", StartWithLinkAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithName("FastSignIn")
            .WithSummary(
                "Signs the server's only administrator in with the one-time link of the browser SFE opened at start, "
                    + "then opens the app."
            )
            .WithDescription(FastSignInDescription);

        session
            .MapPost("/recovery", RequestRecoveryAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithName("RequestAccountRecovery")
            .WithSummary(
                "Asks for a one-time code to recover a server administrator's account; the server shows it only where "
                    + "it runs."
            )
            .WithDescription(RequestAccountRecoveryDescription);

        session
            .MapPost("/recovery/complete", CompleteRecoveryAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithName("CompleteAccountRecovery")
            .WithSummary("Sets a new password with the recovery code, unlocks the account and signs it in.")
            .WithDescription("The account's other sessions end. The code works once.");

        session
            .MapPut("/password", ChangePasswordAsync)
            .RequireRight(Rights.OwnPassword)
            .RequireRateLimiting(SignInRateLimit)
            .WithName("ChangeOwnPassword")
            .WithSummary("Changes the password of the signed-in local account; its other sessions end.");

        session
            .MapPost("/sign-out-everywhere", SignOutEverywhereEndpoints.SignOutOwnAsync)
            .RequireRight(Rights.OwnSessions)
            .WithName("SignOutEverywhere")
            .WithSummary("Ends every other session of the signed-in account; this one is renewed.")
            .WithDescription(
                "Its other browsers and devices sign in again; the links it gave to external players and Flash movies "
                    + "stop. Its access tokens keep working (revoke them on their own)."
            );
    }

    internal static async Task<SessionInfo> DescribeAsync(HttpContext context)
    {
        var services = context.RequestServices;
        var accounts = services.GetRequiredService<AccessService>();
        var state = await services.GetRequiredService<CurrentAccess>().GetAsync();
        var tenants = await accounts.GetCachedTenantsAsync(context.RequestAborted);
        var reachable = state.User is { } user
            ? await services.GetRequiredService<RightsEvaluator>().GetTenantIdsAsync(user.Id, context.RequestAborted)
            : [];
        var guestsAllowed = services
            .GetRequiredService<IOptionsMonitor<SecurityOptions>>()
            .CurrentValue.AnonymousGuests;
        var setup = await services.GetRequiredService<SetupService>().GetStateAsync(context.RequestAborted);

        return new SessionInfo(
            state.User is { } account
                ? new SessionAccount(
                    account.Id,
                    account.UserName,
                    account.DisplayName,
                    account.Kind,
                    account.IsServerAdmin,
                    account.IsLocal
                )
                : null,
            state.Tenant is { } tenant ? ToSession(tenant) : null,
            tenants.Where(t => reachable.Contains(t.Id)).Select(ToSession).ToList(),
            state.User is null && guestsAllowed
                ? tenants.Where(t => t.GuestAccess && !t.Disabled).Select(ToSession).ToList()
                : [],
            setup.Required,
            setup.Available,
            state.Has(Rights.Browse),
            PasswordResetByMail: services.GetRequiredService<MailResets>().IsOn,
            PasswordChangeRequired: state.User?.PasswordChangeRequired == true,
            SingleSignOn: SingleSignOnButton(services),
            Passkeys: state.User is null && await PasskeyButtonAsync(context)
        );
    }

    /// <summary>The provider's name for the sign-in page's button; null when single sign-on can't be used.</summary>
    private static string? SingleSignOnButton(IServiceProvider services)
    {
        var server = services.GetRequiredService<SettingLayers>().ServerLevel();
        return SingleSignOnServices.ProblemOf(server, services.GetRequiredService<IConfiguration>()) is null
            ? server.SingleSignOn.Name.Trim()
            : null;
    }

    /// <summary>
    /// Whether the sign-in page offers passkeys: they work at this address, and some account has one.
    /// </summary>
    private static async Task<bool> PasskeyButtonAsync(HttpContext context) =>
        PasskeySites.Of(context).Party is not null
        && await context
            .RequestServices.GetRequiredService<Core.Access.Passkeys.PasskeyStore>()
            .AnyOnServerAsync(context.RequestAborted);

    private static SessionTenant ToSession(TenantInfo tenant) => new(tenant.Id, tenant.Slug, tenant.Name);

    private static async Task<Ok<SessionInfo>> SignOutAsync(HttpContext context, CancellationToken cancellationToken)
    {
        // A session the proxy opened: the browser signs out of the proxy too, or the proxy signs it in again.
        var signOutAddress = context.User.ProxyKey() is not null
            ? context.RequestServices.GetRequiredService<SettingLayers>().ServerLevel().ProxySignIn.SignOutAddress
            : null;
        await SfeSession.SignOutAsync(context);
        return TypedResults.Ok(await DescribeAsync(context) with { SignOutAddress = signOutAddress });
    }

    private static async Task<Results<Ok<SessionInfo>, ProblemHttpResult>> ChooseGuestTenantAsync(
        [AsParameters] SessionServices services,
        IOptionsMonitor<SecurityOptions> security,
        TenantChoice choice,
        CancellationToken cancellationToken
    )
    {
        var (context, accounts, current, _, _) = services;
        var tenants = await accounts.GetCachedTenantsAsync(cancellationToken);
        var tenant = tenants.FirstOrDefault(t =>
            string.Equals(t.Slug, choice.Tenant?.Trim(), StringComparison.OrdinalIgnoreCase)
        );
        if (tenant is null || !tenant.GuestAccess || tenant.Disabled || !security.CurrentValue.AnonymousGuests)
            return TypedResults.Problem("This space is closed to visitors.", statusCode: StatusCodes.Status404NotFound);

        // As a visitor without an account: a signed-in account browsing as a guest signs out first.
        await SfeSession.SignOutAsync(context);
        context.Response.Cookies.Append(
            SfeSession.GuestTenantCookieName(context.Request),
            tenant.Slug,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                Path = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/",
                Expires = DateTimeOffset.UtcNow.AddYears(1),
            }
        );
        current.Reset(tenant.Slug);
        return TypedResults.Ok(await DescribeAsync(context));
    }

    private static async Task<Results<Ok<SessionInfo>, UnauthorizedHttpResult, ProblemHttpResult>> SwitchTenantAsync(
        [AsParameters] SessionServices services,
        RightsEvaluator rights,
        TenantChoice choice,
        CancellationToken cancellationToken
    )
    {
        var (context, accounts, current, _, _) = services;
        if ((await current.GetAsync()).User is not { } user)
            return TypedResults.Unauthorized();

        var tenants = await accounts.GetCachedTenantsAsync(cancellationToken);
        var tenant = tenants.FirstOrDefault(t =>
            string.Equals(t.Slug, choice.Tenant?.Trim(), StringComparison.OrdinalIgnoreCase)
        );
        if (tenant is null || !(await rights.GetTenantIdsAsync(user.Id, cancellationToken)).Contains(tenant.Id))
        {
            return TypedResults.Problem(
                "This account has no access to that space.",
                statusCode: StatusCodes.Status404NotFound
            );
        }

        await SfeSession.RenewAsync(context, user, tenant.Id);
        return TypedResults.Ok(await DescribeAsync(context));
    }

    private static async Task<Results<Ok<SessionInfo>, ValidationProblem, NotFound>> ChangePasswordAsync(
        HttpContext context,
        AccessService accounts,
        CurrentAccess current,
        PasswordChange change,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        var result = await accounts.ChangeOwnPasswordAsync(
            state.User!.Id,
            change.Current,
            change.Password,
            cancellationToken
        );
        if (result.Status == AccessStatus.NotFound)
            return TypedResults.NotFound();
        if (result.Status != AccessStatus.Ok)
            return TypedResults.ValidationProblem(result.Errors!);

        // The new stamp ended every session of the account, this one included: sign it in again.
        var user = (await accounts.GetSessionUserAsync(state.User.Id, cancellationToken))!;
        await context
            .RequestServices.GetRequiredService<SessionRows>()
            .EndAllAsync(user.Id, context.User.SessionId(), cancellationToken);
        await SfeSession.RenewAsync(context, user, state.TenantId);
        return TypedResults.Ok(await DescribeAsync(context));
    }
}
