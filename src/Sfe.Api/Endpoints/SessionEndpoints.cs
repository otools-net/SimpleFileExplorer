using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Api.Endpoints;

public static class SessionEndpoints
{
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

    public static RouteGroupBuilder MapSessionEndpoints(this RouteGroupBuilder api)
    {
        var session = api.MapGroup("/session").WithTags("Session").SessionOnly();

        MapSignIn(session);

        MapRecovery(session);
        PasswordResetEndpoints.Map(session);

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
            .MapPost("/login", SignIn)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithName("SignIn")
            .WithSummary("Signs in with a name and password.")
            .WithDescription(SignInDescription);

        session.MapPost("/logout", SignOut).AllowAnonymous().WithName("SignOut").WithSummary("Signs out.");

        session
            .MapPost("/guest", ChooseGuestTenant)
            .AllowAnonymous()
            .WithName("BrowseAsGuest")
            .WithSummary(
                "Picks the space a visitor without an account browses, among those open to guests (signs out first)."
            );

        session
            .MapPost("/tenant", SwitchTenant)
            .AllowAnonymous()
            .WithName("SwitchTenant")
            .WithSummary("Switches the signed-in account to another of its spaces.");
    }

    /// <summary>The start link, a forgotten password, a changed one.</summary>
    private static void MapRecovery(RouteGroupBuilder session)
    {
        session
            .MapGet("/start", StartWithLink)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithName("FastSignIn")
            .WithSummary(
                "Signs the server's only administrator in with the one-time link of the browser SFE opened at start, "
                    + "then opens the app."
            )
            .WithDescription(FastSignInDescription);

        session
            .MapPost("/recovery", RequestRecovery)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithName("RequestAccountRecovery")
            .WithSummary(
                "Asks for a one-time code to recover a server administrator's account; the server shows it only where "
                    + "it runs."
            )
            .WithDescription(RequestAccountRecoveryDescription);

        session
            .MapPost("/recovery/complete", CompleteRecovery)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithName("CompleteAccountRecovery")
            .WithSummary("Sets a new password with the recovery code, unlocks the account and signs it in.")
            .WithDescription("The account's other sessions end. The code works once.");

        session
            .MapPut("/password", ChangePassword)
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
            PasswordChangeRequired: state.User?.PasswordChangeRequired == true
        );
    }

    private static SessionTenant ToSession(TenantInfo tenant) => new(tenant.Id, tenant.Slug, tenant.Name);

    private static async Task<Results<Ok<SessionInfo>, ProblemHttpResult>> SignIn(
        [AsParameters] SessionServices services,
        SignInService signIn,
        IConfiguration configuration,
        SignInRequest request,
        CancellationToken cancellationToken
    )
    {
        var (context, accounts, _, throttle, loggers) = services;
        // Counted per name and address (SignInThrottle): a stranger's failures don't lock the account's owner out.
        // An IPv6 visitor counts as its /64 (AddressKeys); the log keeps the address whole. A browser that signed in
        // to this account before counts as itself, wherever it is (KnownDevices).
        var address = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        var devices = context.RequestServices.GetRequiredService<KnownDevices>();
        var device = await devices.DeviceOfAsync(context.Request, request.UserName, accounts, cancellationToken);
        var caller = device is null ? AddressKeys.Of(context) : KnownDevices.ThrottleKey(device);
        var logger = loggers.CreateLogger(typeof(SessionEndpoints));
        var name = request.UserName?.Trim();
        if (throttle.LockedUntil(request.UserName, caller) is { } waiting)
        {
            logger.LogSecurityWarning(
                "Sign-in refused for {User} from {Address}: that address is blocked for that account after wrong "
                    + "passwords",
                name,
                address
            );
            return LockedOut(waiting.UtcDateTime);
        }

        var result = await signIn.SignInAsync(
            request.UserName,
            request.Password,
            device is not null,
            cancellationToken
        );
        switch (result.Status)
        {
            case SignInStatus.LockedOut:
                logger.LogSecurityWarning(
                    "Sign-in refused for {User} from {Address}: the account is locked",
                    name,
                    address
                );
                return LockedOut(result.LockedUntil);
            case SignInStatus.Disabled:
                logger.LogSecurityWarning(
                    "Sign-in refused for {User} from {Address}: the account is disabled",
                    name,
                    address
                );
                return TypedResults.Problem("This account is disabled.", statusCode: StatusCodes.Status400BadRequest);
            case not SignInStatus.Ok:
                if (throttle.Failed(request.UserName, caller) is { } until)
                {
                    logger.LogSecurityWarning(
                        "Sign-in refused for {User} from {Address}: wrong name or password; "
                            + "that address is now blocked for that account until {Until:u}",
                        name,
                        address,
                        until
                    );
                    return LockedOut(until.UtcDateTime);
                }

                logger.LogSecurityWarning(
                    "Sign-in refused for {User} from {Address}: wrong name or password",
                    name,
                    address
                );
                return TypedResults.Problem("Wrong name or password.", statusCode: StatusCodes.Status400BadRequest);
        }

        throttle.Succeeded(request.UserName, caller);
        if (
            ServerModes.IsLocal(configuration)
            && !await accounts.IsAdministratorAsync(result.User!.Id, cancellationToken)
        )
        {
            logger.LogSecurityWarning(
                "Sign-in refused for {User} from {Address}: SFE is in Local mode, only administrators sign in",
                name,
                address
            );
            return TypedResults.Problem(
                LocalAdministratorsOnly,
                statusCode: StatusCodes.Status400BadRequest,
                type: LocalAdministratorsOnlyType
            );
        }

        // The only moment the password is known: a weak one is told, never refused (audit B3).
        var user = result.User!;
        var administrator = await accounts.IsAdministratorAsync(user.Id, cancellationToken);
        var weak =
            PasswordRules.Error(request.Password, user.UserName, accounts.MinimumPasswordLength(administrator))
            is not null;
        // A second step: nobody is signed in until its code comes, with this ticket (SecondStepEndpoints).
        if (await context.RequestServices.GetRequiredService<SecondSteps>().IsOnAsync(user.Id, cancellationToken))
        {
            var ticket = context
                .RequestServices.GetRequiredService<SecondStepTickets>()
                .Issue(user, request.Remember, device, weak);
            return TypedResults.Ok(await DescribeAsync(context) with { SecondStep = ticket });
        }
        return TypedResults.Ok(await SignInCompletion.CompleteAsync(context, user, request.Remember, device, weak));
    }

    private static async Task<RedirectHttpResult> StartWithLink(
        [AsParameters] SessionServices services,
        FastSignIn fastSignIn,
        string? token = null,
        CancellationToken cancellationToken = default
    )
    {
        var (context, accounts, _, _, loggers) = services;
        var home = context.Request.PathBase.HasValue ? context.Request.PathBase.Value + "/" : "/";
        var logger = loggers.CreateLogger(typeof(SessionEndpoints));
        var address = context.Connection.RemoteIpAddress?.ToString();
        if (!LocalVisitor.IsOnThisComputer(context))
        {
            logger.LogSecurityWarning(
                "Fast sign-in refused from {Address}: only a browser on the server's own computer may use it",
                address
            );
            return TypedResults.Redirect(home);
        }

        if (await fastSignIn.RedeemAsync(token, cancellationToken) is not { Disabled: false } user)
        {
            logger.LogSecurityWarning(
                "Fast sign-in refused from {Address}: the link is used, expired or no longer valid",
                address
            );
            return TypedResults.Redirect(home);
        }

        await SfeSession.SignInAsync(context, user, null, persistent: false);
        context.Response.Cookies.Delete(SfeSession.GuestTenantCookieName(context.Request));
        await accounts.RecordSignInAsync(user.Id, cancellationToken);
        logger.LogSecurityWarning(
            "Fast sign-in: {User} signed in with the link of the browser SFE opened at start",
            user.UserName
        );
        return TypedResults.Redirect(home);
    }

    /// <summary>
    /// Makes a recovery code for a local server administrator, shown in the console only when it is new; the log
    /// hears of repeats and of other names at most once a minute (<see cref="RecoveryNotices"/>): anyone may ask.
    /// </summary>
    private static async Task<Ok<RecoveryRequested>> RequestRecovery(
        HttpContext context,
        AccountRecovery recovery,
        RecoveryNotices notices,
        RecoveryRequest request,
        CancellationToken cancellationToken
    )
    {
        var logger = context
            .RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(SessionEndpoints));
        var address = context.Connection.RemoteIpAddress?.ToString();
        if (await recovery.RequestAsync(request.UserName, cancellationToken) is { } pending)
        {
            if (pending.New)
            {
                notices.NewCode(pending.Code.UserName);
                RecoveryConsole.Show(pending.Code, address);
            }

            if (pending.New || notices.LogRepeat(pending.Code.UserName))
            {
                logger.LogSecurityWarning(
                    "Account recovery asked for {User} from {Address}: the code is shown in the console and kept in "
                        + "{File}",
                    pending.Code.UserName,
                    address,
                    recovery.FilePath
                );
            }
        }
        else if (notices.LogOther() is { } leftOut)
        {
            logger.LogSecurityWarning(
                "Account recovery asked for {User} from {Address}: not a local server administrator, no code made "
                    + "({LeftOut} more such asks left out of the log since the last one)",
                request.UserName,
                address,
                leftOut
            );
        }

        // The same answer for every name: it doesn't tell which accounts exist.
        return TypedResults.Ok(new RecoveryRequested((int)AccountRecovery.Lifetime.TotalMinutes));
    }

    private static async Task<Results<Ok<SessionInfo>, ValidationProblem>> CompleteRecovery(
        HttpContext context,
        AccountRecovery recovery,
        SignInThrottle throttle,
        RecoveryCompletion input,
        CancellationToken cancellationToken
    )
    {
        var result = await recovery.CompleteAsync(input.UserName, input.Code, input.Password, cancellationToken);
        if (result.Status != AccessStatus.Ok)
        {
            return TypedResults.ValidationProblem(
                result.Errors
                    ?? new Dictionary<string, string[]>
                    {
                        ["code"] = [result.Problem ?? "The account cannot be recovered."],
                    }
            );
        }

        throttle.Succeeded(input.UserName, AddressKeys.Of(context));
        // Whoever reads the server's console runs the server: its recovery turns the second step off too (5.3b).
        if (
            await context
                .RequestServices.GetRequiredService<SecondSteps>()
                .TurnOffAsync(result.Value!.Id, cancellationToken)
        )
        {
            context
                .RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(SessionEndpoints))
                .LogSecurityWarning(
                    "Second step: {User}'s turned off by the account's recovery",
                    result.Value.UserName
                );
        }
        await SfeSession.SignInAsync(context, result.Value!, context.User.TenantId(), input.Remember);
        context.Response.Cookies.Delete(SfeSession.GuestTenantCookieName(context.Request));
        return TypedResults.Ok(await DescribeAsync(context));
    }

    private static ProblemHttpResult LockedOut(DateTime? until)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(((until ?? DateTime.UtcNow) - DateTime.UtcNow).TotalMinutes));
        return TypedResults.Problem(
            $"Too many failed attempts: try again in {minutes} minute{(minutes == 1 ? "" : "s")}.",
            statusCode: StatusCodes.Status400BadRequest
        );
    }

    private static async Task<Ok<SessionInfo>> SignOut(HttpContext context, CancellationToken cancellationToken)
    {
        await SfeSession.SignOutAsync(context);
        return TypedResults.Ok(await DescribeAsync(context));
    }

    private static async Task<Results<Ok<SessionInfo>, ProblemHttpResult>> ChooseGuestTenant(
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

    private static async Task<Results<Ok<SessionInfo>, UnauthorizedHttpResult, ProblemHttpResult>> SwitchTenant(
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

    private static async Task<Results<Ok<SessionInfo>, ValidationProblem, NotFound>> ChangePassword(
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
