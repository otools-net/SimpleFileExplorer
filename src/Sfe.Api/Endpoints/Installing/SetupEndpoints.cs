using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Hosting.Systemd;
using Microsoft.Extensions.Hosting.WindowsServices;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.ServerSetup;

namespace Otools.Net.Sfe.Api.Endpoints.Installing;

/// <summary>The setup page (<c>api/setup</c>): the first administrator made with the setup code.</summary>
public static class SetupEndpoints
{
    private const string CompleteSetupDescription = """
        Needs the setup code of the server's environment (`Sfe:Setup:Code`, at least 12 characters): without it
        the server cannot be set up from the web. Refused once an administrator exists, unless
        `Sfe:Setup:Recover` is on. A new install (no account yet) set up from the server's own computer, in the
        browser SFE opened or with the link its console shows (its token in the header `X-SFE-Setup-Link`),
        needs no code (`codeRequired` false in `GetSetup`, unless `Sfe:Setup:LocalWithoutCode` is off).
        `fastSignIn` turns on `Sfe:FastSignIn` for the browser SFE opens when it starts.
        """;

    /// <summary>Maps the setup routes (<c>/setup</c>…).</summary>
    public static RouteGroupBuilder MapSetupEndpoints(this RouteGroupBuilder api)
    {
        var setup = api.MapGroup("/setup").WithTags("Session").SessionOnly();

        setup
            .MapGet("/", GetSetupAsync)
            .AllowAnonymous()
            .WithName("GetSetup")
            .WithSummary(
                "Whether the server still needs its first administrator, and whether its environment gives the setup "
                    + "code."
            )
            .WithDescription(
                "`hosting` is told only while the setup can be used (`available`) or to a signed-in caller; "
                    + "otherwise `other`."
            );

        setup
            .MapPost("/", CompleteSetupAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("CompleteSetup")
            .WithSummary("Creates the first administrator (or, with Sfe:Setup:Recover, restores one) and signs it in.")
            .WithDescription(CompleteSetupDescription);

        return api;
    }

    private static async Task<Ok<SetupInfo>> GetSetupAsync(
        HttpContext context,
        SetupService setup,
        AccessService accounts,
        CancellationToken cancellationToken
    )
    {
        var state = await setup.GetStateAsync(cancellationToken);
        // How the server runs tells a scanner on which system: only while the setup page can be used.
        var hosting =
            state.Available || context.User.Identity?.IsAuthenticated == true ? DetectHosting() : HostingKind.Other;
        return TypedResults.Ok(
            new SetupInfo(
                state.Required,
                state.Available,
                state.CodeConfigured,
                state.CodeTooShort,
                state.Recover,
                state.MinimumCodeLength,
                // The first account is a server administrator (Sfe:Security:AdministratorMinimumPasswordLength).
                Math.Max(1, accounts.MinimumPasswordLength(administrator: true)),
                state.LibraryName,
                hosting,
                // Where the code is kept tells about the server: only while the setup page can be used.
                state.CodeGenerated,
                state.CodeGenerated && state.Available ? state.CodeFile : null,
                !await LocalVisitor.SetupCodeWaivedAsync(context)
            )
        );
    }

    private static async Task<Results<Ok<SessionInfo>, ValidationProblem, ProblemHttpResult>> CompleteSetupAsync(
        HttpContext context,
        [AsParameters] SetupServices services,
        SetupInput input,
        CancellationToken cancellationToken
    )
    {
        var (setup, accounts, settings, loggers) = services;
        var before = await setup.GetStateAsync(cancellationToken);
        var result = await setup.CompleteAsync(
            input,
            await LocalVisitor.SetupCodeWaivedAsync(context),
            cancellationToken
        );
        switch (result.Status)
        {
            case AccessStatus.Invalid:
                return TypedResults.ValidationProblem(result.Errors!);
            case not AccessStatus.Ok:
                return TypedResults.Problem(result.Problem, statusCode: StatusCodes.Status409Conflict);
        }

        if (
            input.FastSignIn
            && !await settings.SaveServerValueAsync("fastSignIn", JsonValue.Create(true), cancellationToken)
        )
        {
            loggers
                .CreateLogger(typeof(SetupEndpoints))
                .LogWarning("Fast sign-in stays off: the server's configuration locks it (Sfe:Locked)");
        }

        // A new install starts with the safer defaults (links read-only, plan 6.3); a recovery changes nothing.
        if (before.Required && !before.Recover)
            context.RequestServices.GetRequiredService<InstallationSettings>().WriteNewInstallDefaults();
        await SfeSession.SignInAsync(context, result.Value!, null, persistent: false);
        await accounts.RecordSignInAsync(result.Value!.Id, cancellationToken);
        return TypedResults.Ok(await SessionEndpoints.DescribeAsync(context));
    }

    internal static HostingKind DetectHosting()
    {
        if (WindowsServiceHelpers.IsWindowsService())
            return HostingKind.WindowsService;
        if (SystemdHelpers.IsSystemdService())
            return HostingKind.Systemd;
        if (
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APP_POOL_ID"))
            || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_IIS_PHYSICAL_PATH"))
        )
        {
            return HostingKind.Iis;
        }

        if (Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true")
            return HostingKind.Docker;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPIMAGE")))
            return HostingKind.AppImage;
        return PortableBuild.IsPortable ? HostingKind.Portable : HostingKind.Other;
    }
}
