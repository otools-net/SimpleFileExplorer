using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.LocalName;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.ProxyHeaders;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.WebSecurity;

/// <summary>
/// The exposure check (audit 2026-12 B2, <see cref="ExposureCheck"/>): one test per item, the quiet cases, and its
/// route.
/// </summary>
[TestClass]
public sealed class ExposureCheckTests
{
    private const int Year = 2026;

    private static readonly TenantInfo Closed = Space("Family", guests: false);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ASafeExternalServerHasNothingToSay()
    {
        var check = Check(Safe());

        check.Note(Request("1.1.1.1", https: true));

        Assert.IsEmpty(check.List([Closed], Year - 1, Year));
    }

    [TestMethod]
    public void PlainHttpFromTheInternetIsTold()
    {
        var check = Check(Safe());

        check.Note(Request("192.168.1.20", https: false));
        var fromHome = Ids(check);
        check.Note(Request("1.1.1.1", https: false));

        Assert.IsEmpty(fromHome, "A visitor of the local network isn't the internet");
        CollectionAssert.AreEqual(new[] { ExposureCheck.HttpFromInternet }, Ids(check));
    }

    [TestMethod]
    public void ANameAnnouncedOnTheLocalNetworkIsANotice()
    {
        var localName = new LocalNameStatus();
        var check = Check(Safe(), localName: localName);
        var host = new MdnsHost("photos", "http", 5080, []);

        localName.Set(LocalNameState.Conflict, host);
        var quiet = Ids(check);
        localName.Set(LocalNameState.Announced, host);
        var item = check.List([Closed], null, Year).Single();

        Assert.IsEmpty(quiet, "A name another device took isn't announced");
        Assert.AreEqual(ExposureCheck.LocalNameAnnounced, item.Id);
        Assert.AreEqual(ExposureLevel.Notice, item.Level);
        Assert.AreEqual("photos.local", item.Detail);
        Assert.AreEqual(LocalNameSettings.EnabledKey, item.Setting);
    }

    [TestMethod]
    public void HttpsWithoutRequireHttpsIsTold()
    {
        var off = Check(Safe(), security => security.RequireHttps = false);

        var beforeHttps = Ids(off);
        off.Note(Request("1.1.1.1", https: true));

        Assert.IsEmpty(beforeHttps, "Nothing is known before a request over https");
        var item = off.List([Closed], null, Year).Single();
        Assert.AreEqual(ExposureCheck.HttpsNotRequired, item.Id);
        Assert.AreEqual(ExposureLevel.Warning, item.Level);
        Assert.AreEqual(ExposureCheck.RequireHttpsKey, item.Setting);
    }

    [TestMethod]
    [DataRow("*", true)]
    [DataRow(null, true)]
    [DataRow("files.example.org;*", true)]
    [DataRow("files.example.org", false)]
    public void AnyHostNameIsTold(string? hosts, bool told)
    {
        var settings = Safe();
        settings["AllowedHosts"] = hosts;

        Assert.AreEqual(told, Ids(Check(settings)).Contains(ExposureCheck.AnyHost));
    }

    [TestMethod]
    [DataRow("true", "a-metrics-token-of-32-characters", true)]
    [DataRow("true", null, false)]
    [DataRow("true", "short-token", false)]
    [DataRow("false", "a-metrics-token-of-32-characters", false)]
    public void AMetricsPageOpenToItsTokenIsTold(string enabled, string? token, bool told)
    {
        var settings = Safe();
        settings["Sfe:Metrics:Enabled"] = enabled;
        settings["Sfe:Metrics:Token"] = token;

        var item = Check(settings).List([Closed], null, Year).SingleOrDefault();

        Assert.AreEqual(told, item is { Id: ExposureCheck.MetricsWithToken, Level: ExposureLevel.Notice });
        Assert.AreEqual(told ? ExposureCheck.MetricsTokenKey : null, item?.Setting);
    }

    [TestMethod]
    public void LinksFollowedOutOfTheLibraryAreTold()
    {
        var check = Check(Safe(), security => security.LinksOutsideLibrary = LinksOutsideLibrary.Follow);

        CollectionAssert.AreEqual(new[] { ExposureCheck.LinksFollowed }, Ids(check));
    }

    [TestMethod]
    public void SpacesOpenToGuestsAreNamed()
    {
        var on = Check(Safe(), security => security.AnonymousGuests = true);
        var off = Check(Safe(), security => security.AnonymousGuests = false);
        TenantInfo[] spaces = [Closed, Space("Holidays", guests: true), Space("Old", guests: true, disabled: true)];

        var item = on.List(spaces, null, Year).Single();

        Assert.AreEqual(ExposureCheck.Guests, item.Id);
        Assert.AreEqual("Holidays", item.Detail);
        Assert.IsEmpty(off.List(spaces, null, Year), "One switch turns guests off everywhere");
    }

    [TestMethod]
    [DataRow(Year - 2, true)]
    [DataRow(Year - 1, false)]
    [DataRow(null, false)]
    public void AnOldFfmpegIsTold(int? sourceYear, bool told)
    {
        var items = Check(Safe()).List([Closed], sourceYear, Year);

        Assert.AreEqual(told, items.Any(item => item.Id == ExposureCheck.OldFfmpeg && item.Detail == $"{sourceYear}"));
    }

    [TestMethod]
    [DataRow(MailSecurity.None, "smtp.example.com", true)]
    [DataRow(MailSecurity.None, "192.168.1.1", true)]
    [DataRow(MailSecurity.None, "localhost", false)]
    [DataRow(MailSecurity.None, "127.0.0.1", false)]
    [DataRow(MailSecurity.None, "::1", false)]
    [DataRow(MailSecurity.Auto, "smtp.example.com", false)]
    [DataRow(MailSecurity.StartTls, "smtp.example.com", false)]
    public void MailSentUnencryptedToAnotherComputerIsTold(MailSecurity security, string host, bool told)
    {
        var mail = new MailOptions
        {
            Transport = MailTransport.Smtp,
            Security = security,
            Host = host,
        };
        var local = new Dictionary<string, string?>(Safe()) { [ServerModes.Key] = "Local" };

        var item = Check(Safe()).MailItem(mail);

        Assert.AreEqual(
            told,
            item is { Id: ExposureCheck.MailWithoutTls, Level: ExposureLevel.Notice } && item.Detail == host
        );
        Assert.IsNull(Check(local).MailItem(mail));
        Assert.IsNull(Check(Safe()).MailItem(new MailOptions { Transport = MailTransport.Folder, Host = host }));
    }

    [TestMethod]
    public void SpacesWithWebDavAreToldAndPlainHttpIsAWarning()
    {
        string[] spaces = ["Family", "Work"];
        var local = new Dictionary<string, string?>(Safe()) { [ServerModes.Key] = "Local" };

        var overHttps = Check(Safe()).WebDavItems(spaces).ToList();
        var overHttp = Check(Safe(), security => security.RequireHttps = false).WebDavItems(spaces).ToList();

        var on = overHttps.Single();
        Assert.AreEqual((ExposureCheck.WebDavOn, ExposureLevel.Notice), (on.Id, on.Level));
        Assert.AreEqual("Family, Work", on.Detail);
        Assert.AreEqual(ExposureCheck.WebDavEnabledKey, on.Setting);
        Assert.IsTrue(overHttp.Any(i => i is { Id: ExposureCheck.WebDavWithoutHttps, Level: ExposureLevel.Warning }));
        Assert.IsEmpty(Check(Safe(), security => security.RequireHttps = false).WebDavItems([]));
        Assert.IsEmpty(Check(local).WebDavItems(spaces));
    }

    [TestMethod]
    public void ProxySignInIsToldAndNoOrABroadTrustedProxyIsAWarning()
    {
        var on = new ProxySignInOptions { Enabled = true };
        var local = new Dictionary<string, string?>(Safe()) { [ServerModes.Key] = "Local" };

        var narrow = Check(Safe()).ProxySignInItems(on, Peers("192.0.2.10", "192.0.2.0/24")).ToList();
        var none = Check(Safe()).ProxySignInItems(on, Peers()).ToList();
        var broad = Check(Safe()).ProxySignInItems(on, Peers("10.0.0.0/8", "2001:db8::/48")).ToList();

        Assert.AreEqual((ExposureCheck.ProxySignInOn, "Remote-User"), (narrow.Single().Id, narrow.Single().Detail));
        Assert.IsTrue(none.Any(i => i is { Id: ExposureCheck.ProxySignInWithoutProxy, Level: ExposureLevel.Warning }));
        var wide = broad.Single(i => i.Id == ExposureCheck.ProxySignInBroad);
        Assert.AreEqual((ExposureLevel.Warning, "10.0.0.0/8, 2001:db8::/48"), (wide.Level, wide.Detail));
        Assert.IsEmpty(Check(Safe()).ProxySignInItems(new ProxySignInOptions(), Peers()));
        Assert.IsEmpty(Check(local).ProxySignInItems(on, Peers()));
    }

    private static TrustedPeers Peers(params string[] proxies) =>
        new(Options.Create(new SecurityOptions { TrustedProxies = [.. proxies] }));

    [TestMethod]
    public void SpacesWithPublicLinksAreToldAndPlainHttpIsAWarning()
    {
        string[] spaces = ["Family", "Work"];
        var local = new Dictionary<string, string?>(Safe()) { [ServerModes.Key] = "Local" };

        var overHttps = Check(Safe()).SharesItems(spaces).ToList();
        var overHttp = Check(Safe(), security => security.RequireHttps = false).SharesItems(spaces).ToList();

        var on = overHttps.Single();
        Assert.AreEqual((ExposureCheck.SharesOn, ExposureLevel.Notice), (on.Id, on.Level));
        Assert.AreEqual("Family, Work", on.Detail);
        Assert.AreEqual(ExposureCheck.SharesEnabledKey, on.Setting);
        var warning = overHttp.Single(i => i.Id == ExposureCheck.SharesWithoutHttps);
        Assert.AreEqual((ExposureLevel.Warning, ExposureCheck.RequireHttpsKey), (warning.Level, warning.Setting));
        Assert.IsEmpty(Check(Safe(), security => security.RequireHttps = false).SharesItems([]));
        Assert.IsEmpty(Check(local).SharesItems(spaces));
    }

    [TestMethod]
    public void ALocalServerOnlyTellsAProxyBringingItTheInternet()
    {
        var settings = Safe();
        settings[ServerModes.Key] = "Local";
        settings["AllowedHosts"] = "*";
        var proxy = new UnannouncedProxy(TimeProvider.System, NullLogger<UnannouncedProxy>.Instance);
        var check = Check(settings, security => security.LinksOutsideLibrary = LinksOutsideLibrary.Follow, proxy);

        check.Note(Request("1.1.1.1", https: false));
        var quiet = Ids(check);
        var behindProxy = Request("127.0.0.1", https: false);
        behindProxy.Request.Headers.Referer = "https://files.example.org/";
        proxy.Note(behindProxy);
        var item = check.List([Closed], Year - 5, Year).Single();

        Assert.IsEmpty(quiet);
        Assert.AreEqual(ExposureCheck.Unannounced, item.Id);
        Assert.AreEqual("https://files.example.org", item.Detail);
    }

    [TestMethod]
    public async Task ServerAdministratorsReadItFromTheirRoute()
    {
        using var library = new TestLibrary();
        using var factory = ApiClients.CreateFactory(library);
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        var guest = ApiClients.Create(factory);
        admin.DefaultRequestHeaders.Add(ApiClients.AddressHeader, "127.0.0.1");
        admin.DefaultRequestHeaders.Add("Referer", "https://files.example.org/");

        var report = await admin.GetFromJsonAsync<JsonObject>($"{V1}/system/exposure", TestContext.CancellationToken);
        using var refused = await guest.GetAsync($"{V1}/system/exposure", TestContext.CancellationToken);

        var items = report!["items"]!.AsArray();
        var proxy = items.Single(item => item!["id"]!.GetValue<string>() == ExposureCheck.Unannounced)!;
        Assert.AreEqual("warning", proxy["level"]!.GetValue<string>());
        Assert.AreEqual("https://files.example.org", proxy["detail"]!.GetValue<string>());
        Assert.AreEqual(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    [TestMethod]
    public async Task TheGettingStartedItemIsDoneWhileNothingIsToFix()
    {
        using var library = new TestLibrary();
        using var factory = ApiClients.CreateFactory(library);
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);

        var before = await ExposureItemDoneAsync(admin);
        admin.DefaultRequestHeaders.Add(ApiClients.AddressHeader, "127.0.0.1");
        admin.DefaultRequestHeaders.Add("Referer", "https://files.example.org/");
        var behindProxy = await ExposureItemDoneAsync(admin);

        Assert.IsTrue(before, "Notices alone don't keep it open");
        Assert.IsFalse(behindProxy, "A warning does");
    }

    private async Task<bool> ExposureItemDoneAsync(HttpClient client)
    {
        var view = await client.GetFromJsonAsync<JsonObject>(
            $"{V1}/access/getting-started",
            TestContext.CancellationToken
        );
        return view!["items"]!
            .AsArray()
            .Single(item => item!["id"]!.GetValue<string>() == GettingStartedItems.Exposure)!["done"]!.GetValue<bool>();
    }

    /// <summary>An External server with nothing to tell: host names limited, links read-only, guests off.</summary>
    private static Dictionary<string, string?> Safe() =>
        new() { [ServerModes.Key] = "External", ["AllowedHosts"] = "files.example.org" };

    private static ExposureCheck Check(
        Dictionary<string, string?> settings,
        Action<SecurityOptions>? configure = null,
        UnannouncedProxy? proxy = null,
        LocalNameStatus? localName = null
    )
    {
        var security = new SecurityOptions
        {
            RequireHttps = true,
            LinksOutsideLibrary = LinksOutsideLibrary.ReadOnly,
            AnonymousGuests = false,
        };
        configure?.Invoke(security);
        return new ExposureCheck(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            new Settings(security),
            Options.Create(security),
            proxy ?? new UnannouncedProxy(TimeProvider.System, NullLogger<UnannouncedProxy>.Instance),
            localName ?? new LocalNameStatus(),
            NullLogger<ExposureCheck>.Instance
        );
    }

    private static List<string> Ids(ExposureCheck check) =>
        [.. check.List([Closed], null, Year).Select(item => item.Id)];

    private static DefaultHttpContext Request(string address, bool https)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        context.Request.Scheme = https ? "https" : "http";
        context.Request.Host = new HostString("files.example.org");
        return context;
    }

    private static TenantInfo Space(string name, bool guests, bool disabled = false) =>
        new(name.Length, name.ToLowerInvariant(), name, guests, false, disabled, null, []);

    private sealed class Settings(SecurityOptions value) : IOptionsMonitor<SecurityOptions>
    {
        public SecurityOptions CurrentValue => value;

        public SecurityOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<SecurityOptions, string?> listener) => null;
    }
}
