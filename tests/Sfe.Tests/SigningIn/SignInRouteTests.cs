using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Installing;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Sign-in: passwords, lockouts and throttling, recovery of a locked-out administrator, password hashes, through HTTP.
/// </summary>
[TestClass]
public sealed class SignInRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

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
    public async Task SignInChecksThePasswordAndLocksAfterRepeatedFailures()
    {
        var factory = Factory(settings => settings["Sfe:Security:MaxFailedSignIns"] = "3");
        await ApiClients.SetUpAsync(factory, Token);
        var client = Client(factory);

        using var unknown = await SignInAsync(client, "nobody", "whatever-password");
        var failures = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            using var wrong = await SignInAsync(client, ApiClients.AdminName, "wrong-password");
            failures.Add(wrong.StatusCode);
        }

        using var locked = await SignInAsync(client, ApiClients.AdminName, ApiClients.AdminPassword);

        Assert.AreEqual(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.IsTrue(failures.All(s => s == HttpStatusCode.BadRequest));
        Assert.AreEqual(HttpStatusCode.BadRequest, locked.StatusCode);
        StringAssert.Contains(await locked.Content.ReadAsStringAsync(Token), "Too many failed attempts");
        Assert.IsNull((await GetAsync<SessionInfo>(client, $"{V1}/session")).User);
    }

    [TestMethod]
    public async Task AStrangersFailuresDontLockTheOwnerOut()
    {
        var factory = Factory(settings => settings["Sfe:Security:MaxFailedSignIns"] = "3");
        await ApiClients.SetUpAsync(factory, Token);
        var attacker = ApiClients.CreateFrom(factory, "203.0.113.7");
        var owner = ApiClients.CreateFrom(factory, "192.168.1.20");
        _disposables.Add(attacker);
        _disposables.Add(owner);

        for (var i = 0; i < 3; i++)
            (await SignInAsync(attacker, ApiClients.AdminName, "wrong-password")).Dispose();
        using var attackerLocked = await SignInAsync(attacker, ApiClients.AdminName, ApiClients.AdminPassword);
        using var ownerSignsIn = await SignInAsync(owner, ApiClients.AdminName, ApiClients.AdminPassword);

        Assert.AreEqual(HttpStatusCode.BadRequest, attackerLocked.StatusCode);
        StringAssert.Contains(await attackerLocked.Content.ReadAsStringAsync(Token), "Too many failed attempts");
        Assert.AreEqual(HttpStatusCode.OK, ownerSignsIn.StatusCode);
    }

    [TestMethod]
    public async Task UnknownNamesAreThrottledAsKnownOnes()
    {
        var factory = Factory(settings => settings["Sfe:Security:MaxFailedSignIns"] = "2");
        await ApiClients.SetUpAsync(factory, Token);
        var client = ApiClients.CreateFrom(factory, "203.0.113.8");
        _disposables.Add(client);

        async Task<string> ThirdAnswerAsync(string name)
        {
            for (var i = 0; i < 2; i++)
                (await SignInAsync(client, name, "wrong-password")).Dispose();
            using var third = await SignInAsync(client, name, "wrong-password");
            return await third.Content.ReadAsStringAsync(Token);
        }

        StringAssert.Contains(await ThirdAnswerAsync(ApiClients.AdminName), "Too many failed attempts");
        StringAssert.Contains(
            await ThirdAnswerAsync("nobody"),
            "Too many failed attempts",
            "An unknown name answers as a known one"
        );
    }

    [TestMethod]
    public async Task GuessesFromManyAddressesLockTheAccount()
    {
        var factory = Factory(settings => settings["Sfe:Security:AccountLockoutFailures"] = "4");
        await ApiClients.SetUpAsync(factory, Token);

        for (var i = 0; i < 4; i++)
        {
            using var client = ApiClients.CreateFrom(factory, $"203.0.113.{10 + i}");
            (await SignInAsync(client, ApiClients.AdminName, "wrong-password")).Dispose();
        }

        using var owner = ApiClients.CreateFrom(factory, "192.168.1.20");
        using var locked = await SignInAsync(owner, ApiClients.AdminName, ApiClients.AdminPassword);

        StringAssert.Contains(await locked.Content.ReadAsStringAsync(Token), "Too many failed attempts");
    }

    private string RecoveryFile => Path.Combine(_library.BasePath, "recovery-code.txt");

    /// <summary>
    /// The code the server wrote for <paramref name="userName"/>, as its administrator reads it from the file.
    /// </summary>
    private string RecoveryCodeOf(string userName) =>
        File.ReadAllLines(RecoveryFile).Single(l => l.StartsWith(userName + ": ", StringComparison.Ordinal)).Split(' ')[
            1
        ];

    [TestMethod]
    public async Task ALockedOutAdministratorRecoversWithACodeFromTheConsole()
    {
        var factory = Factory(settings => settings["Sfe:Security:AccountLockoutFailures"] = "3");
        var oldSession = await ApiClients.SetUpAsync(factory, Token);
        _disposables.Add(oldSession);
        // Guesses from many addresses lock the account itself.
        for (var i = 0; i < 3; i++)
        {
            using var attacker = ApiClients.CreateFrom(factory, $"203.0.113.{40 + i}");
            (await SignInAsync(attacker, ApiClients.AdminName, "wrong-password")).Dispose();
        }

        var owner = ApiClients.CreateFrom(factory, "192.168.1.20");
        _disposables.Add(owner);
        using (var locked = await SignInAsync(owner, ApiClients.AdminName, ApiClients.AdminPassword))
        {
            StringAssert.Contains(await locked.Content.ReadAsStringAsync(Token), "Too many failed attempts");
        }

        using var asked = await owner.PostAsJsonAsync(
            $"{V1}/session/recovery",
            new RecoveryRequest(ApiClients.AdminName),
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, asked.StatusCode, await asked.Content.ReadAsStringAsync(Token));
        var code = RecoveryCodeOf(ApiClients.AdminName);
        using var askedAgain = await owner.PostAsJsonAsync(
            $"{V1}/session/recovery",
            new RecoveryRequest(ApiClients.AdminName),
            Token
        );
        var codeAgain = RecoveryCodeOf(ApiClients.AdminName);
        using var wrongCode = await owner.PostAsJsonAsync(
            $"{V1}/session/recovery/complete",
            new RecoveryCompletion(ApiClients.AdminName, "AAAA-BBBB-CCCC-DDDD", "new-admin-password"),
            Token
        );
        using var shortPassword = await owner.PostAsJsonAsync(
            $"{V1}/session/recovery/complete",
            new RecoveryCompletion(ApiClients.AdminName, code, "short"),
            Token
        );
        // Retyped from the console: lower case, without the dashes.
        using var recovered = await owner.PostAsJsonAsync(
            $"{V1}/session/recovery/complete",
            new RecoveryCompletion(
                ApiClients.AdminName,
                code.Replace("-", "").ToLowerInvariant(),
                "new-admin-password"
            ),
            Token
        );
        var session = (await recovered.Content.ReadFromJsonAsync<SessionInfo>(Json, Token))!;
        using var reused = await owner.PostAsJsonAsync(
            $"{V1}/session/recovery/complete",
            new RecoveryCompletion(ApiClients.AdminName, code, "another-password"),
            Token
        );
        using var oldSessionAfter = await oldSession.GetAsync($"{V1}/config", Token);
        using var newPassword = await SignInAsync(Client(factory), ApiClients.AdminName, "new-admin-password");

        Assert.AreEqual(HttpStatusCode.OK, asked.StatusCode);
        Assert.AreEqual(code, codeAgain, "Asking again shows the same code: nobody can replace it");
        Assert.AreEqual(HttpStatusCode.BadRequest, wrongCode.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, shortPassword.StatusCode);
        StringAssert.Contains(await shortPassword.Content.ReadAsStringAsync(Token), "password");
        Assert.AreEqual(HttpStatusCode.OK, recovered.StatusCode, "A wrong attempt doesn't use the code up");
        Assert.AreEqual(ApiClients.AdminName, session.User?.UserName);
        Assert.AreEqual(HttpStatusCode.BadRequest, reused.StatusCode, "A code works once");
        Assert.IsFalse(File.Exists(RecoveryFile), "No code left");
        Assert.AreEqual(HttpStatusCode.Unauthorized, oldSessionAfter.StatusCode, "The other sessions end");
        Assert.AreEqual(HttpStatusCode.OK, newPassword.StatusCode);
    }

    [TestMethod]
    public async Task RecoveryAnswersTheSameForEveryNameAndOnlyServesAdministrators()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        _disposables.Add(admin);
        await CreateUserAsync(
            admin,
            new UserInput(
                "alice",
                Password: "alice-password",
                GroupIds: [(await GroupAsync(admin, BuiltInGroup.Administrators)).Id]
            )
        );
        var visitor = Client(factory);

        using var unknown = await visitor.PostAsJsonAsync(
            $"{V1}/session/recovery",
            new RecoveryRequest("nobody"),
            Token
        );
        // A space's administrator, not the server's: another administrator unlocks it.
        using var notServerAdmin = await visitor.PostAsJsonAsync(
            $"{V1}/session/recovery",
            new RecoveryRequest("alice"),
            Token
        );
        using var completeUnknown = await visitor.PostAsJsonAsync(
            $"{V1}/session/recovery/complete",
            new RecoveryCompletion("alice", "AAAA-BBBB-CCCC-DDDD", "new-alice-password"),
            Token
        );

        Assert.AreEqual(HttpStatusCode.OK, unknown.StatusCode);
        Assert.AreEqual(
            await unknown.Content.ReadAsStringAsync(Token),
            await notServerAdmin.Content.ReadAsStringAsync(Token)
        );
        Assert.IsFalse(File.Exists(RecoveryFile));
        Assert.AreEqual(HttpStatusCode.BadRequest, completeUnknown.StatusCode);
    }

    [TestMethod]
    public async Task RecoveryRestoresALocalAdministrator()
    {
        using (var first = Factory())
            await ApiClients.SetUpAsync(first, Token);

        var recovering = Factory(settings => settings["Sfe:Setup:Recover"] = "true");
        var client = Client(recovering);
        var setup = await GetAsync<SetupInfo>(client, $"{V1}/setup");
        using var browse = await Client(recovering).GetAsync($"{V1}/session", Token);
        using var restored = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput(TestLibrary.SetupCode, "admin", "recovered-password"),
            Token
        );
        using var signIn = await SignInAsync(Client(recovering), "admin", "recovered-password");
        var users = await GetAsync<List<UserInfo>>(client, $"{V1}/access/users?all=true");

        Assert.IsFalse(setup.Required, "The app keeps working during a recovery");
        Assert.IsTrue(setup.Available);
        Assert.IsTrue(setup.Recover);
        Assert.AreEqual(HttpStatusCode.OK, restored.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, signIn.StatusCode);
        Assert.HasCount(1, users, "The administrator was restored, not duplicated");
    }

    [TestMethod]
    public void PasswordHashesVerifyAndTellOldOnes()
    {
        var hash = PasswordHashing.Hash("correct horse");
        var old = hash.Replace($"${PasswordHashing.Iterations}$", "$1000$");

        Assert.IsTrue(PasswordHashing.Verify("correct horse", hash, out var outdated));
        Assert.IsFalse(outdated);
        Assert.IsFalse(PasswordHashing.Verify("wrong horse", hash, out _));
        Assert.IsFalse(PasswordHashing.Verify("correct horse", "garbage", out _));
        Assert.IsFalse(PasswordHashing.Verify("correct horse", null, out _));
        Assert.IsFalse(PasswordHashing.Verify("correct horse", old, out _), "The iteration count is part of the hash");
        Assert.AreNotEqual(hash, PasswordHashing.Hash("correct horse"), "Salted");
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(_library, configure);
        _disposables.Add(factory);
        return factory;
    }

    private HttpClient Client(WebApplicationFactory<Program> factory)
    {
        var client = ApiClients.Create(factory);
        _disposables.Add(client);
        return client;
    }

    private Task<HttpResponseMessage> SignInAsync(HttpClient client, string userName, string password) =>
        client.PostAsJsonAsync($"{V1}/session/login", new SignInRequest(userName, password), Token);

    private async Task<GroupInfo> GroupAsync(HttpClient admin, BuiltInGroup builtIn) =>
        (await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups")).Single(g => g.BuiltIn == builtIn);

    private async Task<UserInfo> CreateUserAsync(HttpClient admin, UserInput input)
    {
        using var response = await admin.PostAsJsonAsync($"{V1}/access/users", input, Json, Token);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<UserInfo>(Json, Token))!;
    }

    private async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Token);
        Assert.AreEqual(
            HttpStatusCode.OK,
            response.StatusCode,
            $"{url}: {await response.Content.ReadAsStringAsync(Token)}"
        );
        return (await response.Content.ReadFromJsonAsync<T>(Json, Token))!;
    }
}
