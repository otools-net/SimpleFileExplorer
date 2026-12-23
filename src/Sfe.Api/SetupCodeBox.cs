using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Core.Access.ServerSetup;

namespace Otools.Net.Sfe.Api;

/// <summary>The box in the console that gives the setup code, and the setup link when it works without one.</summary>
internal static class SetupCodeBox
{
    /// <summary>
    /// After the start, so that the addresses are known and the box is the last thing in the console. The code goes to
    /// the console (the journal under systemd) and never through the logger: the server's log is kept in the database
    /// and in files, which administrators read and backups hold.
    /// </summary>
    public static void Announce(WebApplication app, string setupCode, bool localWithoutCode)
    {
        var address = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()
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
}
