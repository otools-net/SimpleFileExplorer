using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Endpoints.Administration;
using Otools.Net.Sfe.Api.Security.ProxyHeaders;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Setting proxy sign-in up (agents/docs/features/proxy-sign-in.md): its settings checked, its status route telling
/// the administrator's own request, the headers read and the trusted proxies matched.
/// </summary>
[TestClass]
public sealed class ProxySignInSetupTests
{
    private const string Proxy = "192.0.2.10";

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    [TestMethod]
    public async Task TheStatusTellsWhatTheAdministratorsOwnRequestShowed()
    {
        var factory = await FactoryAsync();
        var admin = await AdminFromAsync(factory, Proxy);

        var off = await StatusAsync(admin);
        await SaveAsync(
            admin,
            new() { ["proxySignIn.enabled"] = true, ["proxySignIn.groupsHeader"] = "Remote-Groups" }
        );
        var fromProxy = await StatusAsync(admin, ("Remote-User", "bob"), ("Remote-Groups", "family|work"));
        var direct = await StatusAsync(await AdminFromAsync(factory, "198.51.100.1"), ("Remote-User", "bob"));

        Assert.AreEqual("Proxy sign-in is off.", off.Problem);
        Assert.IsTrue(fromProxy.On);
        Assert.AreEqual((Proxy, true), (fromProxy.Peer, fromProxy.PeerTrusted));
        Assert.AreEqual("bob", fromProxy.Person?.Name);
        CollectionAssert.AreEqual(new[] { "family", "work" }, fromProxy.Person!.Groups.ToArray());
        CollectionAssert.AreEqual(new[] { Proxy, "10.0.0.0/8" }, fromProxy.TrustedProxies.ToArray());
        CollectionAssert.AreEqual(new[] { "10.0.0.0/8" }, fromProxy.Broad.ToArray());
        Assert.AreEqual(("198.51.100.1", false), (direct.Peer, direct.PeerTrusted));
        Assert.IsNull(direct.Person);
    }

    [TestMethod]
    public async Task WrongHeadersAndAddressesAreRefused()
    {
        var factory = await FactoryAsync();
        var admin = await AdminFromAsync(factory, Proxy);

        using var response = await PatchAsync(
            admin,
            new()
            {
                ["proxySignIn.userHeader"] = "Remote User",
                ["proxySignIn.emailHeader"] = "X-Forwarded-For",
                ["proxySignIn.signOutAddress"] = "javascript:alert(1)",
            }
        );
        var problem = await response.Content.ReadAsStringAsync(Cancel);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, problem);
        StringAssert.Contains(problem, "proxySignIn.userHeader");
        StringAssert.Contains(problem, "proxySignIn.emailHeader");
        StringAssert.Contains(problem, "proxySignIn.signOutAddress");
    }

    [TestMethod]
    public void OnlyTheConfiguredProxiesAreTrustedNotThisComputer()
    {
        var peers = new TrustedPeers(
            Options.Create(new SecurityOptions { TrustedProxies = ["192.0.2.10", "172.18.0.0/16", " "] })
        );

        Assert.IsTrue(peers.Contains(IPAddress.Parse("192.0.2.10")));
        Assert.IsTrue(peers.Contains(IPAddress.Parse("::ffff:172.18.3.4")));
        Assert.IsFalse(peers.Contains(IPAddress.Loopback), "this computer only when named");
        Assert.IsFalse(peers.Contains(IPAddress.Parse("192.0.2.11")));
        Assert.IsFalse(peers.Contains(null));
        CollectionAssert.AreEqual(new[] { "172.18.0.0/16" }, peers.Broad().ToArray());
    }

    [TestMethod]
    public void TheHeadersAreReadOnceEachAndCheckedAsTheyCome()
    {
        var options = new ProxySignInOptions { EmailHeader = "Remote-Email", NameHeader = "Remote-Name" };
        var headers = new Microsoft.AspNetCore.Http.HeaderDictionary
        {
            ["Remote-User"] = " ann ",
            ["Remote-Email"] = "not an address",
            ["Remote-Name"] = "Ann Example",
        };
        var repeated = new Microsoft.AspNetCore.Http.HeaderDictionary { ["Remote-User"] = new(["ann", "bob"]) };

        var ann = ProxyPerson.Read(headers, options)!;

        Assert.AreEqual(("ann", null, "Ann Example"), (ann.Name, ann.Email, ann.DisplayName));
        Assert.IsNull(ProxyPerson.Read(repeated, options), "a header sent twice names nobody");
        Assert.AreEqual(
            ann.Key,
            ProxyPerson.Read(new Microsoft.AspNetCore.Http.HeaderDictionary { ["Remote-User"] = "ANN" }, options)!.Key
        );
    }

    private async Task<WebApplicationFactory<Program>> FactoryAsync()
    {
        var factory = ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Security:TrustedProxies:0"] = Proxy;
            settings["Sfe:Security:TrustedProxies:1"] = "10.0.0.0/8";
        });
        _disposables.Add(factory);
        (await ApiClients.SetUpAsync(factory, Cancel)).Dispose();
        return factory;
    }

    private async Task<HttpClient> AdminFromAsync(WebApplicationFactory<Program> factory, string address)
    {
        var admin = await ApiClients.SignInAsync(factory, ApiClients.AdminName, ApiClients.AdminPassword, Cancel);
        admin.DefaultRequestHeaders.Add(ApiClients.AddressHeader, address);
        _disposables.Add(admin);
        return admin;
    }

    private async Task<ProxySignInStatusView> StatusAsync(HttpClient admin, params (string, string)[] headers)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{V1}/proxy-sign-in");
        foreach (var (name, value) in headers)
            request.Headers.Add(name, value);
        using var response = await admin.SendAsync(request, Cancel);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<ProxySignInStatusView>(TokenClients.Json, Cancel))!;
    }

    private async Task SaveAsync(HttpClient admin, Dictionary<string, JsonNode?> values)
    {
        using var response = await PatchAsync(admin, values);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
    }

    private Task<HttpResponseMessage> PatchAsync(HttpClient admin, Dictionary<string, JsonNode?> values) =>
        admin.PatchAsJsonAsync($"{V1}/settings?level=server", new SettingChanges(values, null, null), Cancel);
}
