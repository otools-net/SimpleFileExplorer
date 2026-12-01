using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests;

/// <summary>
/// <c>Sfe:Security:ForwardLimit</c>: a CDN in front of a proxy on this computer. The sign-in rate limit (one a minute
/// per address) shows which address SFE took for the visitor: a second sign-in of the same address is refused.
/// </summary>
[TestClass]
public sealed class ForwardLimitTests
{
    /// <summary>The CDN's range (TEST-NET-1), named in <c>TrustedProxies</c>.</summary>
    private const string Cdn = "192.0.2.0/24";

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task TwoTrustedHopsGiveEachVisitorTheirOwnAddress()
    {
        var factory = await FactoryAsync(forwardLimit: 2);

        using var first = await SignInThroughAsync(factory, "198.51.100.1, 192.0.2.5");
        using var second = await SignInThroughAsync(factory, "198.51.100.2, 192.0.2.5");
        using var firstAgain = await SignInThroughAsync(factory, "198.51.100.1, 192.0.2.6");

        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, second.StatusCode, "Another visitor of the same CDN node");
        Assert.AreEqual(HttpStatusCode.TooManyRequests, firstAgain.StatusCode, "The same visitor by another node");
    }

    [TestMethod]
    public async Task OneHopByDefaultTakesTheCdnForTheVisitor()
    {
        var factory = await FactoryAsync(forwardLimit: null);

        using var first = await SignInThroughAsync(factory, "198.51.100.1, 192.0.2.5");
        using var second = await SignInThroughAsync(factory, "198.51.100.2, 192.0.2.5");

        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, second.StatusCode, "Both seen as the CDN's node");
    }

    [TestMethod]
    public async Task AnAddressSpoofedInFrontIsIgnored()
    {
        var factory = await FactoryAsync(forwardLimit: 3);

        // The visitor sent X-Forwarded-For itself; the CDN appended its address, the local proxy the CDN's.
        using var first = await SignInThroughAsync(factory, "203.0.113.66, 198.51.100.1, 192.0.2.5");
        using var second = await SignInThroughAsync(factory, "203.0.113.67, 198.51.100.1, 192.0.2.5");

        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        Assert.AreEqual(
            HttpStatusCode.TooManyRequests,
            second.StatusCode,
            "198.51.100.1 is not trusted: the reading ends there, whatever comes before it"
        );
    }

    [TestMethod]
    public async Task AnUntrustedHopEndsTheReading()
    {
        var factory = await FactoryAsync(forwardLimit: 2);

        using var first = await SignInThroughAsync(factory, "198.51.100.1, 203.0.113.5");
        using var second = await SignInThroughAsync(factory, "198.51.100.2, 203.0.113.5");

        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, second.StatusCode, "Both seen as 203.0.113.5, not a CDN");
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("11")]
    public void ALimitOutOfRangeStopsTheServer(string limit)
    {
        var factory = ApiClients.CreateFactory(_library, settings => settings["Sfe:Security:ForwardLimit"] = limit);
        _disposables.Add(factory);

        var error = Assert.ThrowsExactly<InvalidOperationException>(() => factory.CreateClient().Dispose());

        StringAssert.Contains(error.Message, "Sfe:Security:ForwardLimit");
    }

    private async Task<WebApplicationFactory<Program>> FactoryAsync(int? forwardLimit)
    {
        var factory = ApiClients.CreateFactory(
            _library,
            settings =>
            {
                settings["Sfe:Security:SignInsPerMinute"] = "1";
                settings["Sfe:Security:TrustedProxies:0"] = Cdn;
                if (forwardLimit is { } limit)
                    settings["Sfe:Security:ForwardLimit"] = limit.ToString(CultureInfo.InvariantCulture);
            }
        );
        _disposables.Add(factory);
        (await ApiClients.SetUpAsync(factory, Token)).Dispose();
        return factory;
    }

    /// <summary>A sign-in through the proxy on this computer, which forwards <paramref name="forwardedFor"/>.</summary>
    private async Task<HttpResponseMessage> SignInThroughAsync(
        WebApplicationFactory<Program> factory,
        string forwardedFor
    )
    {
        using var client = ApiClients.CreateFrom(factory, "127.0.0.1");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        return await client.PostAsJsonAsync(
            $"{V1}/session/login",
            new SignInRequest(ApiClients.AdminName, ApiClients.AdminPassword),
            Token
        );
    }
}
