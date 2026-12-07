using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api;
using Otools.Net.Sfe.Api.Endpoints;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.ChangeFeed;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Api.Endpoints.WebDav;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Monitoring;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.ProxyHeaders;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Paths;

// "--help": the command-line options, grouped, and nothing else.
if (CommandLine.AsksForHelp(args))
{
    Console.Out.WriteLine(CommandLine.HelpText(AppVersion.Version));
    return 0;
}

// "--health [address]": asks the SFE running here whether it is ready (the Docker image's HEALTHCHECK), then stops.
if (HealthProbe.TryRun(args) is { } healthExitCode)
    return healthExitCode;

// "--install-service" / "--uninstall-service" (Windows): register the program as a service, then stop.
if (WindowsServiceSetup.TryRun(args) is { } serviceExitCode)
    return serviceExitCode;

// "--no-browser": the portable packages don't open the browser at start (BrowserLauncher), whatever the settings say.
args = BrowserLauncher.TakeNoBrowser(args, out var noBrowser);

// "--no-logo": no SFE logo in the console at start (StartupLogo).
args = StartupLogo.TakeNoLogo(args, out var noLogo);
StartupLogo.ShowIfWanted(noLogo);

WebApplicationBuilder builder;

// The watchers of the two files below (ResolveFileProvider): nothing else disposes them (see app.Lifetime below).
var watchedFiles = new List<IDisposable>();
try
{
    builder = WebApplication.CreateBuilder(PortableBuild.CreateOptions(args));
    // This machine's own values (appsettings.Local.json, git-ignored) right after appsettings.json, so that
    // appsettings.{Environment}.json still overrides them; after all of them, what the installation page wrote (library
    // folder, address, ffmpeg). The environment and the command line still have the last word.
    var local = new JsonConfigurationSource
    {
        Path = Path.Combine(builder.Environment.ContentRootPath, "appsettings.Local.json"),
        Optional = true,
        ReloadOnChange = true,
    };
    local.ResolveFileProvider();
    var main = builder
        .Configuration.Sources.ToList()
        .FindIndex(source => source is JsonConfigurationSource { Path: "appsettings.json" });
    builder.Configuration.Sources.Insert(
        main >= 0 ? main + 1 : InstallationSettings.AfterAppSettings(builder.Configuration),
        local
    );
    var installation = InstallationSettings.AddTo(
        builder.Configuration,
        InstallationSettings.ResolvePath(builder.Configuration, builder.Environment.ContentRootPath)
    );
    watchedFiles.AddRange(new[] { local.FileProvider, installation.FileProvider }.OfType<IDisposable>());
}
catch (InvalidDataException ex)
{
    return StartupErrors.ConfigurationFile(ex);
}

// Integrates with the service manager when started by one: Windows service or systemd unit (no-op otherwise).
builder.Host.UseWindowsService();
builder.Host.UseSystemd();

// Relative paths in the settings (thumbnail cache, SQLite file, keys) live next to the application.
builder.Services.AddSfeAccess(builder.Configuration, builder.Environment.ContentRootPath);

// Each library (tenant) has its own index, caches and workers (TenantRegistry); requests use their library's.
builder.Services.AddSfeTenancy(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddSfeSecurity(builder.Configuration, builder.Environment.ContentRootPath);

// A Local server (Sfe:Mode) has no visitors without an account.
ServerModes.ApplyTo(builder.Services, builder.Configuration);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase))
);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<SearchProblems>();
builder.Services.Configure<ExceptionHandlerOptions>(options =>
    options.SuppressDiagnosticsCallback = context => SearchProblems.IsQuiet(context.Exception)
);
builder.Services.AddSingleton<LegacyPathLog>();
builder.Services.AddSingleton<StorageUsageCache>();
builder.Services.AddSingleton<ChangeFeedLimit>();
builder.Services.AddSfeMonitoring(builder.Configuration);

// The document carries the application version, each route's rights and the problem type words (ApiDocument).
builder.Services.AddOpenApi(ApiDocument.Configure);

var app = builder.Build();

// Disposing the configuration leaves the file providers it did not create watching (one inotify instance each on
// Linux, 128 per user): the tests start hundreds of servers in one process.
app.Lifetime.ApplicationStopped.Register(() => watchedFiles.ForEach(watcher => watcher.Dispose()));
app.Logger.LogInformation("SFE {Version} ({Commit})", AppVersion.Version, AppVersion.Commit ?? "unknown commit");
app.WarnIfKeysAreOpen();
app.Services.GetRequiredService<ExposureCheck>().LogAtStart();
app.UseSfeMonitoring(); // first: every request counted for the metrics page

// The unversioned paths answer as v1 (LegacyApiPaths): rewritten before routing picks the endpoint, here, where
// WebApplication would have put it.
app.UseMiddleware<LegacyApiPaths>();
app.UseRouting();

// Whether a WebDAV request came through a trusted proxy (its X-Forwarded-Prefix), before the visitor's address
// replaces the proxy's.
app.UseMiddleware<DavPeer>();

// The person a trusted proxy names, read from the connection's own address (never a forwarded one).
app.UseMiddleware<ProxyPeer>();

// The visitor's address and scheme behind a trusted reverse proxy, before anything reads them (sign-in limits, cookie).
app.UseForwardedHeaders();
app.UseMiddleware<ExposureNotes>();
if (app.Services.GetRequiredService<IOptions<SecurityOptions>>().Value.RequireHttps)
    app.UseHsts();

// First, so that every answer (errors and 401s too) carries them.
app.UseMiddleware<SecurityHeaders>();
app.UseExceptionHandler();
app.UseStatusCodePages();

// WebDAV clients' probes of the server's root (OPTIONS /, Office's /_vti_bin).
app.UseMiddleware<DavServerRoot>();

// Who asks (a trusted proxy's person signed in), then what the setup, the CSRF header and the documentation pages require, then each route's rights.
app.UseAuthentication();
app.UseMiddleware<ProxySignIn>();
app.UseMiddleware<AccessTokenAudit>();
app.UseMiddleware<RequestGuard>();
app.UseMiddleware<SecondStepGuard>();
app.UseMiddleware<PasswordChangeGuard>();
app.UseAuthorization();
app.UseRateLimiter();
app.UseMiddleware<TenantMiddleware>();

app.MapOpenApi().RequireRight(Rights.ApiDocs);

// Swagger UI's files are embedded in the Swashbuckle package and served by the app itself.
app.UseSwaggerUI(options =>
{
    options.RoutePrefix = ApiRoutes.Docs[1..];
    // Relative to /api/docs/index.html, so it also works when the app is hosted under a virtual directory.
    options.SwaggerEndpoint("../../openapi/v1.json", "SFE API v1");
    options.DocumentTitle = "SFE API";
    // Swagger UI would otherwise send the OpenAPI document to validator.swagger.io for its validity badge.
    options.ConfigObject.ValidatorUrl = null;
});

app.UseDefaultFiles();
app.MapStaticAssets();

// The probes of Docker, Kubernetes and load balancers, and the metrics page for Prometheus, outside the API.
app.MapSfeMonitoring();

// The accent colour's style sheet that every page links (agents/docs/features/branding.md), outside the API.
app.MapBrandingStyleSheet();

// Answers explaining a refusal or a failure go into the log (ProblemLog).
var api = app.MapGroup(ApiRoutes.Base).LogProblems();
api.MapApiEndpoints();

// The network drive (WebDAV), outside the API.
app.MapDavEndpoints();

// Any other path under /api, of any version: not the client's index.html.
app.MapFallback(ApiRoutes.LegacyBase + "/{*path:nonfile}", () => TypedResults.NotFound()).AllowAnonymous();

app.MapFallbackToFile("index.html");

// The install's version first, read without changing anything: one of an earlier version waits for its update,
// confirmed with the setup code on the update page, before anything touches its databases or settings. Otherwise the
// schema, the first library, the rights added since and the settings are brought up as at every start.
var migration = app.Services.GetRequiredService<MigrationCoordinator>();
await Detached.Run(() => migration.InitializeAsync()); // timers started from here: Detached says why
var setupOptions = app.Services.GetRequiredService<IOptionsMonitor<SetupOptions>>();
var code = setupOptions.CurrentValue;

// The addresses the server listens on from now (the installation page tells when a restart is due).
app.Services.GetRequiredService<InstallationSettings>();
switch (migration.Status)
{
    case MigrationStatus.Required:
        code = EnsureSetupCode(code);
        app.Logger.LogWarning(
            "The databases and settings belong to SFE {Installed}; this is SFE {Version}. "
                + "Nobody can use the app until they are updated: open it in a browser and confirm the update with the "
                + "setup code{Hint}",
            migration.DatabaseVersion ?? "(before 1.37.0)",
            AppVersion.Version,
            code.HasUsableCode
                ? ""
                : $" (set Sfe:Setup:Code to at least {SetupOptions.MinimumCodeLength} characters first, then restart)"
        );
        break;
    case MigrationStatus.Newer:
        app.Logger.LogError(
            "The databases belong to SFE {Installed}, later than this SFE {Version}: install that version again, "
                + "or restore a backup",
            migration.DatabaseVersion,
            AppVersion.Version
        );
        break;
    case MigrationStatus.None:
        try
        {
            var setup = app.Services.GetRequiredService<SetupService>();
            if (await Detached.Run(() => setup.IsRequiredAsync()) || code.Recover)
            {
                code = EnsureSetupCode(code);
                if (!code.HasUsableCode)
                {
                    app.Logger.LogWarning(
                        "No administrator yet and no usable setup code: set Sfe:Setup:Code (e.g. "
                            + "the environment variable Sfe__Setup__Code) to at least {Length} characters, restart, "
                            + "then open the app",
                        SetupOptions.MinimumCodeLength
                    );
                }
                else if (!code.CodeIsGenerated)
                {
                    app.Logger.LogWarning(
                        "No administrator yet: open the app in a browser and enter the setup code (Sfe:Setup:Code) "
                            + "to create one"
                    );
                }
            }
            else if (!string.IsNullOrWhiteSpace(code.Code) && !code.Recover && !code.CodeIsGenerated)
            {
                app.Logger.LogInformation(
                    "Sfe:Setup:Code is set but no longer needed: an administrator exists (keep it for the next update)"
                );
            }
        }
        catch (Exception ex)
        {
            app.Logger.LogError(
                ex,
                "Cannot read the accounts and libraries; nobody can sign in until the database is fixed"
            );
        }
        break;
}

if (
    app.Configuration[InstallationSettings.RootKey] is { Length: > 0 } root
    && !Directory.Exists(LibraryPaths.NormalizeRoot(root))
)
{
    app.Logger.LogWarning(
        "The library folder {Root} does not exist: pick another in Administration › System › Installation (or set "
            + "Sfe:Root)",
        root
    );
}

try
{
    await Detached.Run(() => app.StartAsync());
}
catch (IOException ex) when (ex.InnerException is AddressInUseException)
{
    return StartupErrors.AddressInUse(ex);
}

var newInstall = migration.Status != MigrationStatus.Required && await NewInstallAsync();
if (
    code.CodeIsGenerated
    && (migration.Status == MigrationStatus.Required || code.Recover || await SetupStillRequiredAsync())
)
{
    AnnounceSetupCode(code.Code!, newInstall);
}

await BrowserLauncher.OpenIfWantedAsync(app, noBrowser, migration.IsBlocking, newInstall);
await app.WaitForShutdownAsync();
return 0;

// Without a code in the configuration, the one the server makes itself (data/setup-code.txt), so that nobody has to
// edit a file before the first start or an update.
SetupOptions EnsureSetupCode(SetupOptions current)
{
    if (!string.IsNullOrWhiteSpace(current.Code))
        return current;
    var generated = app.Services.GetRequiredService<GeneratedSetupCode>();
    try
    {
        generated.Ensure();
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        app.Logger.LogError(
            ex,
            "Cannot write the setup code to {Path}: set Sfe:Setup:Code instead",
            generated.FilePath
        );
    }

    return setupOptions.CurrentValue;
}

// The accounts were read once just above: when they can't be, that read logged the error ("Cannot read the accounts
// and libraries") or the databases wait for their update. These two answer no then, without saying it again.
async Task<bool> SetupStillRequiredAsync()
{
    try
    {
        return await app.Services.GetRequiredService<SetupService>().IsRequiredAsync();
    }
    catch (Exception)
    {
        return false;
    }
}

// No account yet: a browser on this computer may set it up without the code (Sfe:Setup:LocalWithoutCode) through the
// setup link (LocalSetupLink), unless the configuration makes the server External (LocalVisitor.SetupCodeWaivedAsync).
async Task<bool> NewInstallAsync()
{
    try
    {
        return setupOptions.CurrentValue.LocalWithoutCode
            && !LocalVisitor.ExternalByConfiguration(app.Services)
            && await app.Services.GetRequiredService<SetupService>().IsFreshAsync();
    }
    catch (Exception)
    {
        return false;
    }
}

// After the start, so that the addresses are known and the box is the last thing in the console. The code goes to the
// console (the journal under systemd) and never through the logger: the server's log is kept in the database and in
// files, which administrators read and backups hold.
void AnnounceSetupCode(string setupCode, bool localWithoutCode)
{
    var address = app
        .Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
        .Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()
        ?.Addresses.FirstOrDefault();
    var url = BrowserLauncher.BrowserUrl(address) ?? "SFE's address";
    var file = app.Services.GetRequiredService<GeneratedSetupCode>().FilePath;
    var link = app.Services.GetRequiredService<LocalSetupLink>().UrlFor(url);
    app.Logger.LogWarning("A setup code is needed: it is shown in the console and kept in {File}", file);
    Console.Out.WriteLine(
        localWithoutCode
            ? $"""

            ==============================================================
              To set SFE up, open this link in a browser on this computer
              (no code needed with it; it works until SFE stops):

                  {link}

              Anywhere else, or without the link, open {url}
              and enter this setup code:

                  {setupCode}

              (also kept in {file})
            ==============================================================
            """
            : $"""

            ==============================================================
              Open {url} in a browser and enter this setup code:

                  {setupCode}

              (also kept in {file})
            ==============================================================
            """
    );
    Console.Out.Flush();
}

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
