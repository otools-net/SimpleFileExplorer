using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Monitoring;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Monitoring;

/// <summary>
/// The metrics page for Prometheus (<see cref="MetricsEndpoints"/>): off by default; on, for this computer only or for
/// whoever sends its token; its text in the exposition format, with the requests, scans and each space's work.
/// </summary>
[TestClass]
public sealed partial class MetricsRouteTests
{
    private const string Secret = "a-metrics-token-of-32-characters";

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
    public async Task ThePageIsMissingUntilItIsTurnedOn()
    {
        var factory = Factory(_ => { });
        Keep(await ApiClients.SetUpAsync(factory, Token));

        using var local = await Keep(ApiClients.CreateFrom(factory, "127.0.0.1")).GetAsync("/metrics", Token);
        using var withToken = await Keep(Bearer(factory, Secret)).GetAsync("/metrics", Token);

        Assert.AreEqual(HttpStatusCode.NotFound, local.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, withToken.StatusCode);
    }

    [TestMethod]
    public async Task WithoutATokenOnlyThisComputerReadsIt()
    {
        var factory = Factory(settings => settings["Sfe:Metrics:Enabled"] = "true");
        Keep(await ApiClients.SetUpAsync(factory, Token));

        using var local = await Keep(ApiClients.CreateFrom(factory, "127.0.0.1")).GetAsync("/metrics", Token);
        using var other = await Keep(ApiClients.CreateFrom(factory, "192.168.1.20")).GetAsync("/metrics", Token);
        using var forwarded = await SendAsync(factory, "127.0.0.1", ("X-Forwarded-For", "203.0.113.9"));
        using var page = await SendAsync(factory, "127.0.0.1", ("Origin", "https://files.example.com"));

        Assert.AreEqual(HttpStatusCode.OK, local.StatusCode);
        Assert.AreEqual(PrometheusText.ContentType, local.Content.Headers.ContentType?.ToString());
        Assert.AreEqual(HttpStatusCode.NotFound, other.StatusCode, "Another computer");
        Assert.AreEqual(HttpStatusCode.NotFound, forwarded.StatusCode, "A proxy on this computer");
        Assert.AreEqual(HttpStatusCode.NotFound, page.StatusCode, "A page of another site");
    }

    [TestMethod]
    public async Task WithATokenWhoeverSendsItReadsIt()
    {
        var factory = Factory(settings =>
        {
            settings["Sfe:Metrics:Enabled"] = "true";
            settings["Sfe:Metrics:Token"] = Secret;
        });
        Keep(await ApiClients.SetUpAsync(factory, Token));

        using var right = await Keep(Bearer(factory, Secret, "192.168.1.20")).GetAsync("/metrics", Token);
        using var none = await Keep(ApiClients.CreateFrom(factory, "127.0.0.1")).GetAsync("/metrics", Token);
        using var wrong = await Keep(Bearer(factory, Secret + "x", "192.168.1.20")).GetAsync("/metrics", Token);
        using var query = await Keep(ApiClients.CreateFrom(factory, "192.168.1.20"))
            .GetAsync($"/metrics?access_token={Secret}", Token);

        Assert.AreEqual(HttpStatusCode.OK, right.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, none.StatusCode, "This computer needs the token too");
        Assert.AreEqual("Bearer", none.Headers.WwwAuthenticate.Single().Scheme);
        Assert.AreEqual(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, query.StatusCode, "Never in the address");
    }

    [TestMethod]
    public async Task ATokenTooShortKeepsThePageClosed()
    {
        var factory = Factory(settings =>
        {
            settings["Sfe:Metrics:Enabled"] = "true";
            settings["Sfe:Metrics:Token"] = "short-token";
        });
        Keep(await ApiClients.SetUpAsync(factory, Token));

        using var sent = await Keep(Bearer(factory, "short-token")).GetAsync("/metrics", Token);
        using var local = await Keep(ApiClients.CreateFrom(factory, "127.0.0.1")).GetAsync("/metrics", Token);

        Assert.AreEqual(HttpStatusCode.NotFound, sent.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, local.StatusCode);
    }

    [TestMethod]
    public async Task WrongMetricsTokensAreNotWrongAccessTokens()
    {
        var factory = Factory(settings =>
        {
            settings["Sfe:Metrics:Enabled"] = "true";
            settings["Sfe:Metrics:Token"] = Secret;
        });
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        var session = await GetAsync<SessionInfo>(admin, $"{V1}/session", Token);
        var access = await CreateAsync(factory, session.User!.Id, new AccessTokenDraft("Script"), Token);

        for (var i = 0; i < 30; i++)
            (await Keep(Bearer(factory, $"wrong-{i}-{Secret}", "192.0.2.50")).GetAsync("/metrics", Token)).Dispose();
        using var config = await Keep(Bearer(factory, access.Secret, "192.0.2.50")).GetAsync($"{V1}/config", Token);

        Assert.AreEqual(HttpStatusCode.OK, config.StatusCode, "The address may still use its access token");
    }

    [TestMethod]
    public async Task ThePageHoldsTheRequestsTheScansAndEachSpacesWorkInTheTextFormat()
    {
        _library.AddFile("Photos/a.jpg", 10);
        _library.AddFile("Photos/b.jpg", 10);
        var factory = Factory(settings => settings["Sfe:Metrics:Enabled"] = "true");
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        await ScanAsync(admin);

        var text = await Keep(ApiClients.CreateFrom(factory, "127.0.0.1")).GetStringAsync("/metrics", Token);

        AssertExpositionFormat(text);
        StringAssert.Contains(text, $"sfe_build_info{{version=\"{Otools.Net.Sfe.Api.AppVersion.Version}\"}} 1");
        StringAssert.Matches(text, new Regex("""sfe_http_requests_total\{area="api",method="POST",code="202"\} 1"""));
        StringAssert.Contains(text, "sfe_space_info{space=\"1\",name=\"");
        StringAssert.Contains(text, "sfe_scan_running{space=\"1\"} 0");
        StringAssert.Contains(text, "sfe_thumbnails_waiting{space=\"1\"} ");
        StringAssert.Contains(text, "sfe_spaces_started 1");
        StringAssert.Contains(text, "process_resident_memory_bytes ");
        var indexed = SampleRegex("sfe_scan_files_indexed_total").Match(text);
        Assert.IsTrue(indexed.Success && double.Parse(indexed.Groups[1].Value) >= 2, "Both files counted");
    }

    /// <summary>
    /// Each metric once with its HELP and TYPE, then samples of it only, each a name, labels and a number.
    /// </summary>
    private static void AssertExpositionFormat(string text)
    {
        var typed = new HashSet<string>();
        string? current = null;
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("# HELP ", StringComparison.Ordinal))
                continue;
            if (line.StartsWith("# TYPE ", StringComparison.Ordinal))
            {
                current = line.Split(' ')[2];
                Assert.IsTrue(typed.Add(current), $"{current} described twice");
                continue;
            }

            var sample = SampleLine().Match(line);
            Assert.IsTrue(sample.Success, $"Not a sample: {line}");
            StringAssert.StartsWith(sample.Groups["name"].Value, current!, line);
        }
    }

    private static Regex SampleRegex(string name) => new($"^{name} (\\S+)$", RegexOptions.Multiline);

    [GeneratedRegex("""^(?<name>[a-zA-Z_:][a-zA-Z0-9_:]*)(\{([a-zA-Z_]+="([^"\\]|\\.)*",?)*\})? \S+$""")]
    private static partial Regex SampleLine();

    private async Task<HttpResponseMessage> SendAsync(
        WebApplicationFactory<Program> factory,
        string address,
        (string Name, string Value) header
    )
    {
        var client = Keep(ApiClients.CreateFrom(factory, address));
        using var request = new HttpRequestMessage(HttpMethod.Get, "/metrics");
        request.Headers.Add(header.Name, header.Value);
        return await client.SendAsync(request, Token);
    }

    private async Task ScanAsync(HttpClient client)
    {
        using (var start = await client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token))
            Assert.AreEqual(HttpStatusCode.Accepted, start.StatusCode);
        for (var i = 0; i < 200; i++)
        {
            if ((await GetAsync<ScanStatus>(client, $"{V1}/scan", Token)).State is not ScanState.Running)
                return;
            await Task.Delay(50, Token);
        }

        Assert.Fail("The scan did not end.");
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>> configure) =>
        Keep(ApiClients.CreateFactory(_library, configure));

    private T Keep<T>(T disposable)
        where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }
}
