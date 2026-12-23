using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Installing;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Api.Endpoints.WebDav;
using Otools.Net.Sfe.Api.LocalName;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.ProxyHeaders;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>What the server runs on and how it is (<c>api/system</c>), for its administrators.</summary>
public static class SystemEndpoints
{
    private const string DownloadBackupDescription = """
        The databases of the accounts and of every library's index (SQLite: copied while the app keeps working;
        SQL Server: `BACKUP DATABASE … COPY_ONLY`, see `Sfe:Backup:SqlServerFolder`), `settings.json`, the
        `appsettings*.json` of the content root, a `manifest.json` saying where each came from and a
        `README.txt`. Thumbnail and trickplay caches are not included. It holds password hashes and connection
        strings.
        """;

    private const string ExposureDescription = """
        Each item has an `id` (`unannounced-proxy`, `http-from-internet`, `https-not-required`, `any-host`, `guests`,
        `links-followed`, `service-local-system`, `old-ffmpeg`, `administrators-without-second-step`,
        `mail-without-tls`, `local-name`, `webdav-on`, `webdav-without-https`, `shares-on`, `shares-without-https`,
        `proxy-sign-in-on`, `proxy-sign-in-no-proxy`, `proxy-sign-in-broad`, `metrics-token`), a `level` (`warning`: to
        fix, `notice`: worth a look on a server for others), a `detail` (the proxy's public address, the spaces open to
        guests, the year of ffmpeg's source, the number of administrators, the SMTP server, the name announced, the
        spaces with WebDAV on, the spaces with public links on, the proxy sign-in's user header, the networks trusted as
        proxies) and the `setting` that changes it. A Local server only reports `unannounced-proxy`. What requests
        showed (https, plain http from the internet, a proxy that doesn't say so) is kept in memory since the start.
        """;

    private const string AddressesDescription = """
        From the addresses the server listens on (`Urls`): one listening on every address (`http://*:5000`) gives this
        computer's addresses on private networks (10.x, 172.16-31.x, 192.168.x); `thisComputerOnly` is true when it
        listens on `localhost` only. While SFE announces its name on the local network (`Sfe:LocalName:Enabled`),
        `http://<name>.local:<port>` comes last. The client adds the virtual directory. Nothing is given inside a
        container.
        """;

    /// <summary>Maps the system routes (<c>/system</c>…).</summary>
    public static RouteGroupBuilder MapSystemEndpoints(this RouteGroupBuilder api)
    {
        var system = api.MapGroup("/system").WithTags("System");

        system
            .MapGet("/info", async (LibraryPaths paths, Ffmpeg ffmpeg) =>
                TypedResults.Ok(
                    new SystemInfo(
                        paths.Root,
                        new FfmpegInfo(ffmpeg.Configured, ffmpeg.ExecutablePath, await ffmpeg.GetVersionAsync())
                    )
                )
            )
            .RequireRight(Rights.ServerSettings)
            .WithName("GetSystemInfo")
            .WithSummary("Where the library browsed is on the server's disk, and the ffmpeg executable found.");

        system
            .MapGet("/addresses", GetAddresses)
            .RequireRight(Rights.ServerSettings)
            .WithName("GetNetworkAddresses")
            .WithSummary("The addresses phones on the local network may open SFE at, for its QR code.")
            .WithDescription(AddressesDescription);

        system
            .MapGet("/exposure", GetExposureAsync)
            .RequireRight(Rights.ServerSettings)
            .WithName("GetExposure")
            .WithSummary("What the server knows about how it is exposed to the internet, as items to look at.")
            .WithDescription(ExposureDescription);

        system
            .MapGet(
                "/backup",
                async (BackupSources backups, MigrationCoordinator migration, CancellationToken cancellationToken) =>
                    MigrationEndpoints.BackupFile(
                        await backups.WriteAsync(migration.DatabaseVersion, cancellationToken)
                    )
            )
            .RequireRight(Rights.Backup)
            .WithName("DownloadBackup")
            .WithSummary("Downloads a backup (zip) of the databases and the configuration files.")
            .WithDescription(DownloadBackupDescription);

        return api;
    }

    private static Ok<NetworkAddresses> GetAddresses(IServer server, LocalNameStatus localName)
    {
        var bound = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var (origins, thisComputerOnly) = LocalNetworkAddresses.Describe(bound, LocalNetworkAddresses.OfThisComputer());
        // Last: some phones (older Android) don't look names up by mDNS; the addresses work everywhere.
        if (localName.Origin is { } named)
            origins = [.. origins, named];
        return TypedResults.Ok(new NetworkAddresses(origins, thisComputerOnly));
    }

    private static async Task<Ok<ExposureReport>> GetExposureAsync(
        ExposureCheck check,
        AccessService accounts,
        Ffmpeg ffmpeg,
        HttpContext context,
        CancellationToken cancellationToken
    )
    {
        var services = context.RequestServices;
        var items = check.List(
            await accounts.GetCachedTenantsAsync(cancellationToken),
            await ffmpeg.GetSourceYearAsync(),
            services.GetRequiredService<TimeProvider>().GetUtcNow().Year
        );
        var count = await services.GetRequiredService<SecondSteps>().AdministratorsWithoutAsync(cancellationToken);
        var mail = check.MailItem(services.GetRequiredService<MailSending>().Options);
        ExposureItem?[] more = [check.SecondStepItem(count), mail];
        var webDav = check.WebDavItems(await services.GetRequiredService<DavSpaces>().NamesOnAsync(cancellationToken));
        var shares = check.SharesItems(
            await services.GetRequiredService<SharedSpaces>().NamesOnAsync(cancellationToken)
        );
        var proxy = check.ProxySignInItems(
            services.GetRequiredService<SettingLayers>().ServerLevel().ProxySignIn,
            services.GetRequiredService<TrustedPeers>()
        );
        return TypedResults.Ok(
            new ExposureReport([.. items, .. more.OfType<ExposureItem>(), .. webDav, .. shares, .. proxy])
        );
    }
}
