using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.SigningIn;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// The sessions of an account listed and ended one by one (audit B6, plan 5.2b): one's own, another account's by its
/// administrators; sign out everywhere and a new password remove the rows too.
/// </summary>
[TestClass]
public sealed class SessionListTests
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
    public async Task OneEndsAnotherOfItsSessionsAndSeesWhichIsThisOne()
    {
        await UserAsync("sam");
        var laptop = await SignInAsync("sam");
        var phone = await SignInAsync("sam");

        var listed = await ListAsync(laptop, $"{V1}/me/sessions");
        var phones = listed.Single(s => !s.Current);
        using var ended = await laptop.DeleteAsync($"{V1}/me/sessions/{phones.Id}", Token);

        Assert.HasCount(2, listed);
        Assert.AreEqual(1, listed.Count(s => s.Current));
        Assert.AreEqual(HttpStatusCode.NoContent, ended.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusAsync(phone));
        Assert.AreEqual(HttpStatusCode.OK, await StatusAsync(laptop));
    }

    [TestMethod]
    public async Task AnAdministratorSeesAndEndsAnAccountsSessions()
    {
        var sam = await UserAsync("sam");
        var samsBrowser = await SignInAsync("sam");
        var robin = await SignInAsync((await UserAsync("robin")).UserName);

        var listed = await ListAsync(_admin, $"{V1}/access/users/{sam.Id}/sessions");
        using var notRobins = await robin.GetAsync($"{V1}/access/users/{sam.Id}/sessions", Token);
        using var ended = await _admin.DeleteAsync($"{V1}/access/users/{sam.Id}/sessions/{listed[0].Id}", Token);

        Assert.HasCount(1, listed);
        Assert.IsFalse(listed[0].Current);
        Assert.AreEqual(HttpStatusCode.Forbidden, notRobins.StatusCode, "No right to manage accounts");
        Assert.AreEqual(HttpStatusCode.NoContent, ended.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusAsync(samsBrowser));
    }

    [TestMethod]
    public async Task SignOutEverywhereAndANewPasswordRemoveTheRows()
    {
        var sam = await UserAsync("sam");
        var here = await SignInAsync("sam");
        await SignInAsync("sam");
        await SignInAsync("sam");

        using (await here.PostAsync($"{V1}/session/sign-out-everywhere", null, Token)) { }
        var afterSignOut = await ListAsync(here, $"{V1}/me/sessions");
        using (
            await _admin.PutAsJsonAsync(
                $"{V1}/access/users/{sam.Id}",
                new UserInput("sam", Password: "a-new-sam-password", GroupIds: [.. sam.Groups.Select(g => g.GroupId)]),
                Json,
                Token
            )
        ) { }
        var afterPassword = await ListAsync(_admin, $"{V1}/access/users/{sam.Id}/sessions");

        Assert.HasCount(1, afterSignOut, "Only this one");
        Assert.IsTrue(afterSignOut[0].Current);
        Assert.IsEmpty(afterPassword);
    }

    [TestMethod]
    public async Task ASignInFromANewAddressIsToldToTheOtherSessions()
    {
        await UserAsync("sam");
        var home = await SignInFromAsync("sam", "198.51.100.1");
        var stranger = await SignInFromAsync("sam", "203.0.113.9");
        var homeAgain = await SignInFromAsync("sam", "198.51.100.1");

        var toldHome = await ListNewAsync(home);
        var toldStranger = await ListNewAsync(stranger);
        var toldHomeAgain = await ListNewAsync(homeAgain);

        Assert.AreEqual("203.0.113.9", toldHome.Single().Address, "The first sign-in ever is no news");
        Assert.IsEmpty(toldStranger, "Not told to itself");
        Assert.HasCount(1, toldHomeAgain, "A known address is no news either");
    }

    private async Task<HttpClient> SignInFromAsync(string name, string address)
    {
        var client = ApiClients.CreateFrom(_factory, address);
        _disposables.Add(client);
        using var answer = await client.PostAsJsonAsync(
            $"{V1}/session/login",
            new SignInRequest(name, $"{name}-password"),
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, answer.StatusCode);
        return client;
    }

    private async Task<List<SessionInfoRow>> ListNewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<SessionInfoRow>>($"{V1}/me/sessions/new-sign-ins", Json, Token))!;

    private async Task<UserInfo> UserAsync(string name) =>
        await CreateUserAsync(_admin, name, [(await GroupAsync(_admin, BuiltInGroup.Users, Token)).Id], Token);

    private async Task<HttpClient> SignInAsync(string name)
    {
        var client = await ApiClients.SignInAsync(_factory, name, $"{name}-password", Token);
        _disposables.Add(client);
        return client;
    }

    private async Task<List<SessionView>> ListAsync(HttpClient client, string url) =>
        (await client.GetFromJsonAsync<List<SessionView>>(url, Json, Token))!;

    private async Task<HttpStatusCode> StatusAsync(HttpClient client)
    {
        using var answer = await client.GetAsync($"{V1}/config", Token);
        return answer.StatusCode;
    }
}
