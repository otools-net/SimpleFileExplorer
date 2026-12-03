using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.WebSecurity;

/// <summary>
/// A reverse proxy on this computer that sends no forwarding header (nginx's bare <c>proxy_pass</c>, audit 2026-12
/// B1) is noticed from the browser's headers and told once (<see cref="UnannouncedProxy"/>).
/// </summary>
[TestClass]
public sealed class UnannouncedProxyTests
{
    private const string PublicPage = "https://files.example.org";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ThePublicPageIsNotedOnceWithItsTime()
    {
        var clock = new SettableClock(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var (proxy, log) = Create(clock);

        proxy.Note(Request(("Referer", PublicPage + "/library?path=a"), ("Sec-Fetch-Site", "same-origin")));
        clock.Now = clock.Now.AddMinutes(5);
        proxy.Note(Request(("Origin", "https://other.example.org")));

        Assert.AreEqual(PublicPage, proxy.Seen?.Page);
        Assert.AreEqual(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), proxy.Seen?.At);
        Assert.HasCount(1, log.Entries, log.ToString());
        StringAssert.Contains(log.Entries.Single(), PublicPage);
        StringAssert.Contains(log.Entries.Single(), "proxy_set_header X-Forwarded-For");
    }

    [TestMethod]
    [DataRow("127.0.0.1", "Referer=http://localhost:5080/", DisplayName = "this computer's own page")]
    [DataRow("127.0.0.1", "Referer=http://[::1]:5080/", DisplayName = "this computer's own page in IPv6")]
    [DataRow("127.0.0.1", "Origin=null", DisplayName = "the Flash viewer's frame of no origin")]
    [DataRow("127.0.0.1", "Origin=not an address", DisplayName = "an Origin that can't be read")]
    [DataRow("127.0.0.1", "Referer=https://files.example.org/|Sec-Fetch-Site=cross-site", DisplayName = "another site")]
    [DataRow(
        "127.0.0.1",
        "Referer=https://files.example.org/|X-Forwarded-For=198.51.100.4",
        DisplayName = "said proxy"
    )]
    [DataRow("127.0.0.1", "Referer=https://files.example.org/|X-Original-For=198.51.100.4", DisplayName = "resolved")]
    [DataRow("203.0.113.7", "Referer=https://files.example.org/", DisplayName = "another computer")]
    [DataRow("127.0.0.1", "", DisplayName = "curl on this computer")]
    public void OtherRequestsAreNotTakenForASilentProxy(string address, string headers)
    {
        var (proxy, log) = Create(new SettableClock(DateTimeOffset.UnixEpoch));
        var pairs = headers
            .Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .Select(pair => (pair[0], pair[1]))
            .ToArray();

        proxy.Note(Request(pairs, address));

        Assert.IsNull(proxy.Seen);
        Assert.IsEmpty(log.Entries);
    }

    [TestMethod]
    public async Task TheServerNoticesItThroughItsPipeline()
    {
        using var library = new TestLibrary();
        using var factory = ApiClients.CreateFactory(library);
        var client = ApiClients.CreateFrom(factory, "127.0.0.1");
        client.DefaultRequestHeaders.Add("Referer", PublicPage + "/");

        using (await client.GetAsync($"{V1}/session", TestContext.CancellationToken)) { }

        Assert.AreEqual(PublicPage, factory.Services.GetRequiredService<UnannouncedProxy>().Seen?.Page);
    }

    private static (UnannouncedProxy Proxy, WarningLog Log) Create(TimeProvider clock)
    {
        var log = new WarningLog();
        var loggers = LoggerFactory.Create(log.AddTo);
        return (new UnannouncedProxy(clock, loggers.CreateLogger<UnannouncedProxy>()), log);
    }

    private static DefaultHttpContext Request(params (string Name, string Value)[] headers) =>
        Request(headers, "127.0.0.1");

    private static DefaultHttpContext Request((string Name, string Value)[] headers, string address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        context.Request.Host = new HostString("localhost", 8080);
        foreach (var (name, value) in headers)
            context.Request.Headers[name] = value;
        return context;
    }

    private sealed class SettableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
