using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests;

/// <summary>
/// The known-device cookie (<see cref="KnownDevices"/>, audit B4): the owner's browser keeps signing in while strangers
/// lock the account; a copied cookie guesses no faster than anyone; another account's cookie gives nothing.
/// </summary>
[TestClass]
public sealed class KnownDeviceTests
{
    private const string Owner = "198.51.100.20";

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    /// <summary>What a sign-in answered.</summary>
    private enum Answer
    {
        SignedIn,
        Wrong,
        Locked,
    }

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        // The account locks after 6 wrong passwords from anywhere; an address after 3 for a name.
        _factory = ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Security:AccountLockoutFailures"] = "6";
            settings["Sfe:Security:MaxFailedSignIns"] = "3";
            settings["Sfe:Security:SignInsPerMinute"] = "1000";
        });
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
    public async Task TheOwnersBrowserSignsInWhileStrangersLockTheAccount()
    {
        var owner = Browser(Owner);
        Assert.AreEqual(Answer.SignedIn, await SignInAsync(owner, ApiClients.AdminPassword));
        await LockAsync(ApiClients.AdminName);

        var stranger = await SignInAsync(Browser("203.0.113.66"), ApiClients.AdminPassword);
        var again = await SignInAsync(owner, ApiClients.AdminPassword);

        Assert.AreEqual(Answer.Locked, stranger, "Locked for a browser it doesn't know, even with the password");
        Assert.AreEqual(Answer.SignedIn, again, "Its known browser gets in");
    }

    [TestMethod]
    public async Task ACopiedCookieGuessesNoFasterThanAnyone()
    {
        var owner = Browser(Owner);
        Assert.AreEqual(Answer.SignedIn, await SignInAsync(owner, ApiClients.AdminPassword));

        var answers = new List<Answer>();
        for (var i = 0; i < 4; i++)
            answers.Add(await SignInAsync(owner, "wrong-guess"));
        var right = await SignInAsync(owner, ApiClients.AdminPassword);

        CollectionAssert.AreEqual(
            new[] { Answer.Wrong, Answer.Wrong, Answer.Locked, Answer.Locked },
            answers,
            "Its own limit, as an address's"
        );
        Assert.AreEqual(Answer.Locked, right, "It waits like anyone");
    }

    [TestMethod]
    public async Task AnotherAccountsCookieGivesNothing()
    {
        await CreateUserAsync(_admin, "samuel", [(await GroupAsync(_admin, BuiltInGroup.Users, Token)).Id], Token);
        var shared = Browser(Owner);
        Assert.AreEqual(Answer.SignedIn, await SignInAsync(shared, ApiClients.AdminPassword));
        await LockAsync("samuel");

        var other = await SignInAsync(shared, "samuel-password", "samuel");

        Assert.AreEqual(Answer.Locked, other, "The administrator's device is no key to another account");
    }

    /// <summary>Six wrong passwords from six addresses: the account locks.</summary>
    private async Task LockAsync(string userName)
    {
        for (var i = 0; i < 6; i++)
            await SignInAsync(Browser($"203.0.113.{100 + i}"), "wrong-guess", userName);
    }

    private HttpClient Browser(string address)
    {
        var client = ApiClients.CreateFrom(_factory, address);
        _disposables.Add(client);
        return client;
    }

    private async Task<Answer> SignInAsync(HttpClient client, string password, string userName = ApiClients.AdminName)
    {
        using var answer = await client.PostAsJsonAsync(
            $"{V1}/session/login",
            new SignInRequest(userName, password),
            Token
        );
        var body = await answer.Content.ReadAsStringAsync(Token);
        if (answer.StatusCode == HttpStatusCode.OK)
            return Answer.SignedIn;
        return body.Contains("Too many failed attempts", StringComparison.Ordinal) ? Answer.Locked : Answer.Wrong;
    }
}
