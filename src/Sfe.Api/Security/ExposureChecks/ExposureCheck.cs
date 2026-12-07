using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Principal;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.LocalName;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.ProxyHeaders;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Api.Security.ExposureChecks;

/// <summary>
/// What the server knows about how it is exposed (audit 2026-12 B2): the configuration, read when asked, and what the
/// requests showed (<see cref="Note"/>: two flags, each set once). A Local server only reports a proxy bringing it the
/// internet's visitors (<see cref="UnannouncedProxy"/>); the rest is about External servers, used by others. Kept in
/// memory: a restart starts again from the configuration.
/// </summary>
public sealed class ExposureCheck(
    IConfiguration configuration,
    IOptionsMonitor<SecurityOptions> security,
    IOptions<SecurityOptions> started,
    UnannouncedProxy unannouncedProxy,
    LocalNameStatus localName,
    ILogger<ExposureCheck> logger
)
{
    /// <summary>Requests come from the internet over plain http.</summary>
    public const string HttpFromInternet = "http-from-internet";

    /// <summary>A proxy brings requests without being named in the settings.</summary>
    public const string Unannounced = "unannounced-proxy";

    /// <summary>https is not required.</summary>
    public const string HttpsNotRequired = "https-not-required";

    /// <summary>Any host name is answered.</summary>
    public const string AnyHost = "any-host";

    /// <summary>A library lets visitors in without an account.</summary>
    public const string Guests = "guests";

    /// <summary>Links inside the libraries are followed.</summary>
    public const string LinksFollowed = "links-followed";

    /// <summary>The Windows service runs as LocalSystem.</summary>
    public const string ServiceAsLocalSystem = "service-local-system";

    /// <summary>ffmpeg is old.</summary>
    public const string OldFfmpeg = "old-ffmpeg";

    /// <summary>Administrators sign in without a second step.</summary>
    public const string AdministratorsWithoutSecondStep = "administrators-without-second-step";

    /// <summary>Mail goes to another computer without TLS.</summary>
    public const string MailWithoutTls = "mail-without-tls";

    /// <summary>SFE announces its name on the local network (mDNS): every device there learns it is here.</summary>
    public const string LocalNameAnnounced = "local-name";

    /// <summary>Spaces answer WebDAV (the network drive).</summary>
    public const string WebDavOn = "webdav-on";

    /// <summary>
    /// WebDAV is on while https isn't required: Basic sign-in carries the access token in clear over plain http.
    /// </summary>
    public const string WebDavWithoutHttps = "webdav-without-https";

    /// <summary>The setting that turns WebDAV on.</summary>
    public const string WebDavEnabledKey = "Sfe:WebDav:Enabled";

    /// <summary>Spaces give public links to people without an account.</summary>
    public const string SharesOn = "shares-on";

    /// <summary>
    /// Public links are on while https isn't required: a link's address, its password and the guest's pass cookie
    /// travel in clear over plain http.
    /// </summary>
    public const string SharesWithoutHttps = "shares-without-https";

    /// <summary>The setting that turns public links on in a space.</summary>
    public const string SharesEnabledKey = "Sfe:Shares:Enabled";

    /// <summary>A trusted proxy's header signs people in (agents/docs/features/proxy-sign-in.md).</summary>
    public const string ProxySignInOn = "proxy-sign-in-on";

    /// <summary>Proxy sign-in is on, but no proxy is trusted: nobody signs in that way.</summary>
    public const string ProxySignInWithoutProxy = "proxy-sign-in-no-proxy";

    /// <summary>
    /// Proxy sign-in is on, and a whole network is trusted: every computer in it could name anyone in the header.
    /// </summary>
    public const string ProxySignInBroad = "proxy-sign-in-broad";

    /// <summary>The setting naming the trusted proxies.</summary>
    public const string TrustedProxiesKey = "Sfe:Security:TrustedProxies";

    /// <summary>
    /// The metrics page answers whoever sends its token, from anywhere (agents/docs/features/health-and-metrics.md).
    /// Without a token it answers this computer only: no item then.
    /// </summary>
    public const string MetricsWithToken = "metrics-token";

    /// <summary>The setting holding the metrics page's token.</summary>
    public const string MetricsTokenKey = "Sfe:Metrics:Token";

    /// <summary>ffmpeg's source counts as old from this many years before the current one.</summary>
    public const int FfmpegAgeYears = 2;

    /// <summary>The setting requiring https.</summary>
    public const string RequireHttpsKey = "Sfe:Security:RequireHttps";

    private int _httpFromInternet;
    private int _httpsSeen;

    private bool IsExternal => ServerModes.InEffect(configuration) == ServerMode.External;

    /// <summary>
    /// "Use https only" as in effect: the cookie's policy and HSTS are set up at start (Program.cs reads these options
    /// then), so a value saved since counts after a restart.
    /// </summary>
    private bool RequiresHttps => started.Value.RequireHttps;

    /// <summary>
    /// Looks at a request after <c>UseForwardedHeaders</c>: https seen, or http from a public address. Each is noted
    /// (and logged when it matters) once; afterwards a request costs two reads.
    /// </summary>
    public void Note(HttpContext context)
    {
        if (context.Request.IsHttps)
        {
            if (Volatile.Read(ref _httpsSeen) == 0 && Interlocked.Exchange(ref _httpsSeen, 1) == 0)
                WarnIfHttpsNotRequired();
            return;
        }

        if (
            Volatile.Read(ref _httpFromInternet) == 0
            && context.Connection.RemoteIpAddress is { } address
            && OutboundPolicy.IsPublic(address)
            && Interlocked.Exchange(ref _httpFromInternet, 1) == 0
            && IsExternal
        )
        {
            logger.LogSecurityWarning(
                "A visitor of the internet ({Address}) reached SFE over plain http: passwords and cookies travel in "
                    + "clear. Put SFE behind a reverse proxy with https (Administration › Overview: exposure check).",
                address
            );
        }
    }

    /// <summary>
    /// What the check finds now. The spaces and the year of ffmpeg's source are read by the caller (they live in the
    /// database and in a space's services); <c>year</c> is the current one.
    /// </summary>
    /// <summary>
    /// The item of administrators without a second step (plan 5.3d), on an External server while some have none and
    /// it isn't required: <paramref name="count"/> of them.
    /// </summary>
    public ExposureItem? SecondStepItem(int count) =>
        IsExternal && count > 0
            ? new ExposureItem(
                AdministratorsWithoutSecondStep,
                ExposureLevel.Notice,
                count.ToString(CultureInfo.InvariantCulture),
                "Sfe:Security:RequireSecondStep"
            )
            : null;

    /// <summary>
    /// The item of mail sent unencrypted (<see cref="MailSecurity.None"/>) to an SMTP server that is not this
    /// computer, on an External server: the SMTP password and the reset codes cross the network in clear. The SMTP
    /// server's name is its detail.
    /// </summary>
    public ExposureItem? MailItem(MailOptions mail) =>
        IsExternal
        && mail is { Transport: MailTransport.Smtp, Security: MailSecurity.None, Host: { Length: > 0 } host }
        && !IsThisComputer(host.Trim())
            ? new ExposureItem(MailWithoutTls, ExposureLevel.Notice, host.Trim(), "Sfe:Mail:Security")
            : null;

    /// <summary>
    /// The items of the network drive on an External server (agents/docs/features/webdav-server.md, §5): the spaces
    /// with WebDAV on (<paramref name="spaces"/>, their names), and a warning while https isn't required.
    /// </summary>
    public IEnumerable<ExposureItem> WebDavItems(IReadOnlyList<string> spaces)
    {
        if (!IsExternal || spaces.Count == 0)
            yield break;
        if (!RequiresHttps)
            yield return new ExposureItem(WebDavWithoutHttps, ExposureLevel.Warning, Setting: RequireHttpsKey);
        yield return new ExposureItem(WebDavOn, ExposureLevel.Notice, string.Join(", ", spaces), WebDavEnabledKey);
    }

    /// <summary>
    /// The items of public shares on an External server (agents/docs/features/public-shares.md, §7): the spaces with
    /// public links on (<paramref name="spaces"/>, their names), and a warning while https isn't required.
    /// </summary>
    public IEnumerable<ExposureItem> SharesItems(IReadOnlyList<string> spaces)
    {
        if (!IsExternal || spaces.Count == 0)
            yield break;
        if (!RequiresHttps)
            yield return new ExposureItem(SharesWithoutHttps, ExposureLevel.Warning, Setting: RequireHttpsKey);
        yield return new ExposureItem(SharesOn, ExposureLevel.Notice, string.Join(", ", spaces), SharesEnabledKey);
    }

    /// <summary>
    /// The items of proxy sign-in on an External server (agents/docs/features/proxy-sign-in.md): on (the user header),
    /// and a warning while no proxy is trusted or a whole network is (<paramref name="peers"/>).
    /// </summary>
    public IEnumerable<ExposureItem> ProxySignInItems(ProxySignInOptions options, TrustedPeers peers)
    {
        if (!IsExternal || !options.Enabled)
            yield break;
        if (peers.IsEmpty)
        {
            yield return new ExposureItem(ProxySignInWithoutProxy, ExposureLevel.Warning, Setting: TrustedProxiesKey);
        }
        else if (peers.Broad() is { Count: > 0 } broad)
        {
            yield return new ExposureItem(
                ProxySignInBroad,
                ExposureLevel.Warning,
                string.Join(", ", broad),
                TrustedProxiesKey
            );
        }
        yield return new ExposureItem(ProxySignInOn, ExposureLevel.Notice, options.UserHeader, "Sfe:ProxySignIn");
    }

    /// <summary>What makes the server exposed, as the page lists it.</summary>
    public IReadOnlyList<ExposureItem> List(IReadOnlyList<TenantInfo> tenants, int? ffmpegSourceYear, int year)
    {
        var items = new List<ExposureItem>();
        if (unannouncedProxy.Seen is { } proxy)
            items.Add(new ExposureItem(Unannounced, ExposureLevel.Warning, proxy.Page));
        if (!IsExternal)
            return items;

        if (Volatile.Read(ref _httpFromInternet) == 1)
            items.Add(new ExposureItem(HttpFromInternet, ExposureLevel.Warning));
        if (Volatile.Read(ref _httpsSeen) == 1 && !RequiresHttps)
            items.Add(new ExposureItem(HttpsNotRequired, ExposureLevel.Warning, Setting: RequireHttpsKey));
        items.AddRange(ConfigurationItems());
        if (localName is { State: LocalNameState.Announced or LocalNameState.Starting, Host: { } host })
        {
            items.Add(
                new ExposureItem(LocalNameAnnounced, ExposureLevel.Notice, host.HostName, LocalNameSettings.EnabledKey)
            );
        }

        if (OpenToGuests(tenants) is { Length: > 0 } open)
            items.Add(new ExposureItem(Guests, ExposureLevel.Notice, open, "Sfe:Security:AnonymousGuests"));
        if (ffmpegSourceYear is { } source && source <= year - FfmpegAgeYears)
        {
            var detail = source.ToString(CultureInfo.InvariantCulture);
            items.Add(new ExposureItem(OldFfmpeg, ExposureLevel.Notice, detail, "Sfe:Thumbnails:FfmpegPath"));
        }

        return items;
    }

    /// <summary>
    /// The getting-started item of an External server: done while nothing is to fix (no
    /// <see cref="ExposureLevel.Warning"/>, which depends on neither the spaces nor ffmpeg); null on a Local server.
    /// </summary>
    public bool? NothingToFix() =>
        IsExternal ? !List([], null, 0).Any(item => item.Level == ExposureLevel.Warning) : null;

    /// <summary>The items the configuration alone tells, logged at start on an External server.</summary>
    public void LogAtStart()
    {
        if (!IsExternal)
            return;
        foreach (var item in ConfigurationItems())
        {
            logger.LogSecurityWarning(
                "Exposure check: {Item}{Setting} (Administration › Overview)",
                item.Id,
                item.Setting is { } setting ? $", see {setting}" : ""
            );
        }
    }

    /// <summary>
    /// Host names not limited, links followed out of the libraries, a Windows service as Local System, the metrics
    /// page open to its token.
    /// </summary>
    private IEnumerable<ExposureItem> ConfigurationItems()
    {
        var hosts = configuration["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(hosts) || hosts.Split(';').Any(host => host.Trim() == "*"))
            yield return new ExposureItem(AnyHost, ExposureLevel.Notice, Setting: "AllowedHosts");
        if (security.CurrentValue.LinksOutsideLibrary == LinksOutsideLibrary.Follow)
        {
            yield return new ExposureItem(
                LinksFollowed,
                ExposureLevel.Notice,
                Setting: "Sfe:Security:LinksOutsideLibrary"
            );
        }

        if (OperatingSystem.IsWindows() && RunsAsLocalSystem())
            yield return new ExposureItem(ServiceAsLocalSystem, ExposureLevel.Notice);
        if (MetricsOpenToItsToken())
            yield return new ExposureItem(MetricsWithToken, ExposureLevel.Notice, Setting: MetricsTokenKey);
    }

    /// <summary>The metrics page is on with a token it accepts (a shorter one keeps it closed).</summary>
    private bool MetricsOpenToItsToken() =>
        configuration.GetSection("Sfe:Metrics").Get<MetricsOptions>() is { Enabled: true, Token: { } token }
        && token.Length >= MetricsOptions.MinimumTokenLength;

    private static bool IsThisComputer(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || (System.Net.IPAddress.TryParse(host, out var address) && System.Net.IPAddress.IsLoopback(address));

    [SupportedOSPlatform("windows")]
    private static bool RunsAsLocalSystem()
    {
        if (!WindowsServiceHelpers.IsWindowsService())
            return false;
        using var identity = WindowsIdentity.GetCurrent();
        return identity.IsSystem;
    }

    /// <summary>The names of the spaces guests may open, comma-separated; empty when guests are off.</summary>
    private string OpenToGuests(IReadOnlyList<TenantInfo> tenants) =>
        security.CurrentValue.AnonymousGuests
            ? string.Join(", ", tenants.Where(t => t.GuestAccess && !t.Disabled).Select(t => t.Name))
            : "";

    private void WarnIfHttpsNotRequired()
    {
        if (IsExternal && !RequiresHttps)
        {
            logger.LogSecurityWarning(
                "Requests arrive over https but {Setting} is off: the session cookie may still be sent over http, "
                    + "and browsers aren't told to keep to https (HSTS). Turn it on, then restart SFE.",
                RequireHttpsKey
            );
        }
    }
}
