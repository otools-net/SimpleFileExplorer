using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Sign out everywhere (audit B6): one's own other sessions, or an administrator's action on another account under the
/// rule of passwords; access tokens stay.
/// </summary>
[TestClass]
public sealed class SignOutEverywhereTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        _admin = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _admin.Dispose();
        _factory.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task OnesOtherSessionsEndThisOneStaysAndTokensKeepWorking()
    {
        var sam = await UserAsync("sam", BuiltInGroup.Users);
        var here = await SignInAsync("sam");
        var elsewhere = await SignInAsync("sam");
        var token = await CreateAsync(_factory, sam.Id, new("Backup script"), Token);
        var script = Keep(Bearer(_factory, token.Secret));

        using var signedOut = await here.PostAsync($"{V1}/session/sign-out-everywhere", null, Token);

        Assert.AreEqual(HttpStatusCode.OK, signedOut.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, await StatusAsync(here), "This session is renewed");
        Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusAsync(elsewhere));
        Assert.AreEqual(HttpStatusCode.OK, await StatusAsync(script), "Access tokens stay");
    }

    [TestMethod]
    public async Task AnAdministratorSignsAnotherAccountOut()
    {
        var sam = await UserAsync("sam", BuiltInGroup.Users);
        var samsBrowser = await SignInAsync("sam");

        using var signedOut = await _admin.PostAsync($"{V1}/access/users/{sam.Id}/sign-out", null, Token);
        using var unknown = await _admin.PostAsync($"{V1}/access/users/{sam.Id + 100}/sign-out", null, Token);

        Assert.AreEqual(HttpStatusCode.NoContent, signedOut.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusAsync(samsBrowser));
        Assert.AreEqual(HttpStatusCode.OK, await StatusAsync(_admin));
    }

    [TestMethod]
    public async Task ASpaceAdministratorCantSignOutAServerAdministrator()
    {
        await UserAsync("spaceadmin", BuiltInGroup.Administrators);
        var spaceAdmin = await SignInAsync("spaceadmin");
        var serverAdmin = (await GetAsync<List<UserInfo>>(_admin, $"{V1}/access/users")).Single(u => u.IsServerAdmin);

        using var refused = await spaceAdmin.PostAsync($"{V1}/access/users/{serverAdmin.Id}/sign-out", null, Token);

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, await StatusAsync(_admin));
    }

    private async Task<UserInfo> UserAsync(string name, BuiltInGroup group) =>
        await CreateUserAsync(_admin, name, [(await GroupAsync(_admin, group, Token)).Id], Token);

    private async Task<HttpClient> SignInAsync(string name) =>
        Keep(await ApiClients.SignInAsync(_factory, name, $"{name}-password", Token));

    private HttpClient Keep(HttpClient client)
    {
        _disposables.Add(client);
        return client;
    }

    private async Task<HttpStatusCode> StatusAsync(HttpClient client)
    {
        using var answer = await client.GetAsync($"{V1}/config", Token);
        return answer.StatusCode;
    }

    private async Task<T> GetAsync<T>(HttpClient client, string url) =>
        (await System.Net.Http.Json.HttpClientJsonExtensions.GetFromJsonAsync<T>(client, url, Json, Token))!;
}
