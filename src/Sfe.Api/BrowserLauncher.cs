using System.Diagnostics;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Otools.Net.Sfe.Api.Endpoints.Installing;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Opens the app in the default browser once it listens, for a portable package started by hand (a double click on
/// Windows, the AppImage on a desktop): its user shouldn't have to know the address. Never for a service; off with
/// <see cref="SfeOptions.OpenBrowser"/> (configuration or System › Start-up) or <see cref="NoBrowserArgument"/>. With
/// <see cref="SfeOptions.FastSignIn"/>, the browser opens a one-time link that signs the only administrator in.
/// </summary>
internal static class BrowserLauncher
{
    /// <summary>Command-line switch that keeps the browser closed, whatever the settings say.</summary>
    public const string NoBrowserArgument = "--no-browser";

    /// <summary>
    /// The arguments without <see cref="NoBrowserArgument"/>, which the configuration would read as a key taking the
    /// next argument as its value.
    /// </summary>
    public static string[] TakeNoBrowser(string[] args, out bool noBrowser) =>
        CommandLine.TakeSwitch(args, "no-browser", out noBrowser);

    /// <summary>
    /// Opens the app in the browser once the server listens, when it runs on a desktop and the settings and command
    /// line want it.
    /// </summary>
    /// <param name="app">The app, started.</param>
    /// <param name="noBrowser"><c>--no-browser</c> was given.</param>
    /// <param name="updateDue">An update waits: the browser opens the update page.</param>
    /// <param name="newInstall">No account yet and the setup may skip the code here: the browser opens the setup
    /// link.</param>
    public static async Task OpenIfWantedAsync(WebApplication app, bool noBrowser, bool updateDue, bool newInstall)
    {
        if (
            noBrowser
            || !PortableBuild.IsPortable
            || SetupEndpoints.DetectHosting() is not (HostingKind.Portable or HostingKind.AppImage)
            || !Environment.UserInteractive
        )
        {
            return;
        }

        // The configuration, then System › Start-up (settings.json); readable before an update too (nothing is
        // written).
        if (!app.Services.GetRequiredService<SettingLayers>().ServerLevel().OpenBrowser)
            return;

        var address = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()
            ?.Addresses.FirstOrDefault();
        if (BrowserUrl(address) is not { } url)
            return;
        var target = newInstall ? app.Services.GetRequiredService<LocalSetupLink>().UrlFor(url) : url;
        // Not while an update is due: the session routes wait for it.
        if (!updateDue && await TryFastSignInAsync(app) is { } token)
            target = $"{url}{FastSignIn.Route}?token={token}";
        TryOpen(app, target, url);
    }

    /// <summary>A one-time sign-in token if fast sign-in applies; null when the accounts can't be read.</summary>
    private static async Task<string?> TryFastSignInAsync(WebApplication app)
    {
        try
        {
            return await app.Services.GetRequiredService<FastSignIn>().IssueAsync();
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning(ex, "Fast sign-in skipped: cannot read the accounts");
            return null;
        }
    }

    /// <summary>The default browser opened on <paramref name="target"/>; else the log gives the address.</summary>
    private static void TryOpen(WebApplication app, string target, string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            app.Logger.LogInformation(ex, "Cannot open a browser: open {Url} yourself", url);
        }
    }

    /// <summary>
    /// A listening address as a browser on this computer reaches it (<c>http://[::]:5080</c> →
    /// <c>http://localhost:5080/</c>).
    /// </summary>
    internal static string? BrowserUrl(string? address)
    {
        if (string.IsNullOrEmpty(address))
            return null;
        var url = address
            .Replace("://*", "://localhost")
            .Replace("://+", "://localhost")
            .Replace("://0.0.0.0", "://localhost")
            .Replace("://[::]", "://localhost");
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? uri.GetLeftPart(UriPartial.Authority) + "/"
            : null;
    }
}
